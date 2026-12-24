using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using GameFlow.Core.Enums;
using GameFlow.Core.Models;

namespace GameFlow.Infrastructure.Runtime.Slots;

/// <summary>Ephemeral, per-slot TLS session. Only standard pad fields cross the wire.</summary>
public sealed class PadLink : IDisposable
{
    private sealed record Sample(ControllerSnapshot? Pad, long Time);
    private readonly ConcurrentDictionary<TcpClient, Sample> guests = new();
    private readonly CancellationTokenSource stop = new();
    private readonly Lock sampleGate = new();
    private ControllerSnapshot? local;
    private long localTime;
    private TcpListener? server;
    private volatile bool connected;
    private volatile bool failed;
    private const int Size = 10;
    private const int StaleAfterMs = 300;
    private static readonly ButtonId[] Buttons = Enum.GetValues<ButtonId>();

    private PadLink() { }

    public string Invite { get; private init; } = "";
    public bool Failed => failed;
    public bool Connected => connected;
    public int GuestCount => guests.Count;
    public int Port { get; private init; }
    public IReadOnlyList<string> HostAddresses { get; private init; } = [];

    // The listener binds IPv4 on all interfaces. Prefer the LAN interface
    // with a gateway, but keep VPN and secondary addresses available too.
    internal static IReadOnlyList<string> LocalAddresses()
    {
        try
        {
            var candidates = new List<(IPAddress Address, bool Gateway)>();
            foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (adapter.OperationalStatus != OperationalStatus.Up ||
                    adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                try
                {
                    var properties = adapter.GetIPProperties();
                    var gateway = properties.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork);
                    foreach (var entry in properties.UnicastAddresses)
                        candidates.Add((entry.Address, gateway));
                }
                catch (NetworkInformationException) { /* Adapter disconnected during enumeration. */ }
            }
            return OrderAddresses(candidates);
        }
        catch (Exception ex) when (ex is NetworkInformationException or PlatformNotSupportedException or SocketException)
        {
            // Address discovery is optional. The listener can still accept guests.
            return [];
        }
    }

    internal static string[] OrderAddresses(IEnumerable<(IPAddress Address, bool Gateway)> candidates) =>
        candidates.Where(c => c.Address.AddressFamily == AddressFamily.InterNetwork &&
                !IPAddress.IsLoopback(c.Address) && !c.Address.Equals(IPAddress.Any))
            .OrderBy(c => c.Address.GetAddressBytes() switch
            {
                [10, _, _, _] or [172, >= 16 and <= 31, _, _] or [192, 168, _, _] => 0,
                [169, 254, _, _] => 2,
                _ => 1,
            })
            .ThenByDescending(c => c.Gateway)
            .Select(c => c.Address.ToString()).Distinct().ToArray();

    public static PadLink Host(int port, bool loopbackOnly = false)
    {
        IReadOnlyList<string> addresses = loopbackOnly ? [IPAddress.Loopback.ToString()] : LocalAddresses();
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=GameFlow", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var ephemeral = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddDays(1));
        // Schannel requires an imported key container for server credentials.
        var cert = X509CertificateLoader.LoadPkcs12(ephemeral.Export(X509ContentType.Pfx), null);
        var listener = new TcpListener(loopbackOnly ? IPAddress.Loopback : IPAddress.Any, port);
        try { listener.Start(16); }
        catch { cert.Dispose(); throw; }
        var secret = RandomNumberGenerator.GetBytes(24);
        var link = new PadLink
        {
            server = listener,
            Port = ((IPEndPoint)listener.LocalEndpoint).Port,
            HostAddresses = addresses,
            Invite = Convert.ToBase64String([.. cert.GetCertHash(HashAlgorithmName.SHA256), .. secret]),
        };
        _ = Task.Run(() => link.ListenAsync(listener, cert, secret));
        return link;
    }

    public static PadLink Join(string address, int port, string invite)
    {
        var bytes = Convert.FromBase64String(invite);
        if (bytes.Length != 56 || string.IsNullOrWhiteSpace(address)) throw new FormatException();
        var link = new PadLink { Port = port };
        _ = Task.Run(() => link.SendAsync(address, bytes));
        return link;
    }

    public void Publish(ControllerSnapshot? pad)
    {
        if (Invite.Length != 0 || stop.IsCancellationRequested) return;
        lock (sampleGate)
        {
            local = pad;
            localTime = Environment.TickCount64;
        }
    }

    public void AppendGuests(List<ControllerSnapshot> output)
    {
        if (stop.IsCancellationRequested) return;
        foreach (var pair in guests)
            if (Environment.TickCount64 - pair.Value.Time < StaleAfterMs && pair.Value.Pad is { } pad)
                output.Add(pad);
    }

    private async Task ListenAsync(TcpListener listener, X509Certificate2 cert, byte[] secret)
    {
        var tasks = new List<Task>();
        try
        {
            while (!stop.IsCancellationRequested)
            {
                var client = await listener.AcceptTcpClientAsync(stop.Token);
                tasks.RemoveAll(t => t.IsCompleted);
                if (tasks.Count >= 16) { client.Dispose(); continue; }
                tasks.Add(ReceiveAsync(client, cert, secret));
            }
        }
        catch (Exception ex) when (IsTransportError(ex)) { failed = !stop.IsCancellationRequested; }
        finally
        {
            Interlocked.Exchange(ref server, null)?.Stop();
            await Task.WhenAll(tasks);
            cert.Dispose();
        }
    }

    private static bool IsTransportError(Exception ex) =>
        ex is IOException or SocketException or AuthenticationException or OperationCanceledException
            or ObjectDisposedException or ArgumentException or CryptographicException or InvalidOperationException;

    private async Task ReceiveAsync(TcpClient client, X509Certificate2 cert, byte[] secret)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
            timeout.CancelAfter(5000);
            client.NoDelay = true;
            using var stream = new SslStream(client.GetStream());
            await stream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = cert }, timeout.Token);
            var auth = new byte[secret.Length];
            await stream.ReadExactlyAsync(auth, timeout.Token);
            if (!CryptographicOperations.FixedTimeEquals(secret, auth)) return;
            await stream.WriteAsync(new byte[] { 1 }, timeout.Token);
            var frame = new byte[Size];
            long window = Environment.TickCount64;
            int received = 0;
            long? previous = null;
            while (true)
            {
                timeout.CancelAfter(2000);
                await stream.ReadExactlyAsync(frame, timeout.Token);
                long now = Environment.TickCount64;
                // Once the slot has released a stalled guest, old TCP data
                // must never press those controls again. Require a fresh join.
                if (previous.HasValue && now - previous.Value >= StaleAfterMs) return;
                previous = now;
                if (now - window >= 1000) { window = now; received = 0; }
                if (++received > 250) return;
                guests[client] = new(Decode(frame), now);
            }
        }
        catch (Exception ex) when (IsTransportError(ex)) { System.Diagnostics.Trace.TraceWarning("GameFlow peer closed: {0}", ex.Message); }
        finally { guests.TryRemove(client, out _); client.Dispose(); }
    }

    private async Task SendAsync(string address, byte[] invite)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
            timeout.CancelAfter(8000);
            using var client = new TcpClient { NoDelay = true };
            await client.ConnectAsync(address, Port, timeout.Token);
            using var stream = new SslStream(client.GetStream(), false, (_, cert, _, _) =>
                cert != null && CryptographicOperations.FixedTimeEquals(
                    cert.GetCertHash(HashAlgorithmName.SHA256), invite.AsSpan(0, 32)));
            await stream.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = "GameFlow" }, timeout.Token);
            await stream.WriteAsync(invite.AsMemory(32), timeout.Token);
            var frame = new byte[Size];
            await stream.ReadExactlyAsync(frame.AsMemory(0, 1), timeout.Token);
            if (frame[0] != 1) throw new IOException();
            connected = true;
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(10));
            while (await timer.WaitForNextTickAsync(timeout.Token))
            {
                timeout.CancelAfter(2000);
                ControllerSnapshot? sample;
                lock (sampleGate)
                    sample = Environment.TickCount64 - localTime < 200 ? local : null;
                Encode(sample, frame);
                await stream.WriteAsync(frame, timeout.Token);
            }
        }
        catch (Exception ex) when (IsTransportError(ex)) { failed = !stop.IsCancellationRequested; }
        finally { connected = false; }
    }

    private static void Encode(ControllerSnapshot? pad, byte[] frame)
    {
        Array.Clear(frame);
        if (pad == null) return;
        frame[0] = 1;
        foreach (var b in pad.Buttons)
            frame[(int)b / 8] |= (byte)(1 << ((int)b % 8));
        static byte Axis(float value) => (byte)(128 + MathF.Round(Math.Clamp(value, -1, 1) * 127));
        frame[4] = Axis(pad.LeftStick.X);
        frame[5] = Axis(pad.LeftStick.Y);
        frame[6] = Axis(pad.RightStick.X);
        frame[7] = Axis(pad.RightStick.Y);
        frame[8] = (byte)(Math.Clamp(pad.LeftTrigger, 0, 1) * 255);
        frame[9] = (byte)(Math.Clamp(pad.RightTrigger, 0, 1) * 255);
    }

    private static ControllerSnapshot? Decode(byte[] frame)
    {
        if ((frame[0] & 1) == 0) return null;
        ButtonMask buttons = default;
        foreach (var b in Buttons)
            if (b != ButtonId.None) buttons[b] = (frame[(int)b / 8] & (1 << ((int)b % 8))) != 0;
        static float Axis(byte value) => Math.Max(-1, (value - 128) / 127f);
        return new ControllerSnapshot
        {
            DeviceName = "GameFlow",
            Buttons = buttons,
            LeftStick = new(Axis(frame[4]), Axis(frame[5])),
            RightStick = new(Axis(frame[6]), Axis(frame[7])),
            LeftTrigger = frame[8] / 255f,
            RightTrigger = frame[9] / 255f,
            Timestamp = DateTimeOffset.UtcNow,
        };
    }

    public void Dispose()
    {
        stop.Cancel();
        Interlocked.Exchange(ref server, null)?.Stop();
        guests.Clear();
        lock (sampleGate) local = null;
    }
}
