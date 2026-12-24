using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.SignalR.Client;
using Nexus.Agent.Security;

namespace Nexus.Agent.Desktop;

internal static class Program
{
    [DllImport("user32.dll")]
    private static extern bool SetCursorPos(int X, int Y);

    [DllImport("user32.dll")]
    private static extern void mouse_event(uint dwFlags, int dx, int dy, uint dwData, UIntPtr dwExtraInfo);

    private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    private const uint MOUSEEVENTF_LEFTUP = 0x0004;
    private const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
    private const uint MOUSEEVENTF_RIGHTUP = 0x0010;

    [STAThread]
    static async Task Main()
    {
        ApplicationConfiguration.Initialize();

        var identityStore = new AgentIdentityStore();
        using var cts = new CancellationTokenSource();

        while (!cts.IsCancellationRequested)
        {
            var state = identityStore.LoadState();
            var cert = identityStore.LoadClientCertificate();
            if (state is null || cert is null)
            {
                await Task.Delay(TimeSpan.FromSeconds(10), cts.Token);
                continue;
            }

            try
            {
                await RunRelayLoopAsync(state, cert, cts.Token);
            }
            catch
            {
                await Task.Delay(TimeSpan.FromSeconds(10), cts.Token);
            }
        }
    }

    private static async Task RunRelayLoopAsync(AgentIdentityState state, X509Certificate2 cert, CancellationToken ct)
    {
        await using var conn = new HubConnectionBuilder()
            .WithUrl($"{state.ServerUrl}/hubs/remote", options =>
            {
                options.ClientCertificates ??= new X509CertificateCollection();
                options.ClientCertificates.Add(cert);
            })
            .WithAutomaticReconnect(new[] { TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30) })
            .Build();

        conn.Reconnected += async _ =>
        {
            try { await conn.InvokeAsync("RegisterDesktopHelper", state.DeviceId, cert.Thumbprint, ct); } catch { }
        };

        conn.On<Guid>("CaptureScreen", async (sessionId) =>
        {
            try
            {
                var (b64, w, h) = CapturePrimaryScreenJpegBase64(55L);
                await conn.InvokeAsync("DeliverScreenFrame", sessionId, b64, w, h, ct);
            }
            catch { }
        });

        conn.On<double, double, string>("MouseClick", (xNorm, yNorm, button) =>
        {
            var bounds = Screen.PrimaryScreen?.Bounds ?? new Rectangle(0, 0, 1920, 1080);
            var x = bounds.Left + (int)Math.Clamp(xNorm * bounds.Width, 0, bounds.Width - 1);
            var y = bounds.Top + (int)Math.Clamp(yNorm * bounds.Height, 0, bounds.Height - 1);
            SetCursorPos(x, y);

            if (string.Equals(button, "right", StringComparison.OrdinalIgnoreCase))
            {
                mouse_event(MOUSEEVENTF_RIGHTDOWN, x, y, 0, UIntPtr.Zero);
                mouse_event(MOUSEEVENTF_RIGHTUP, x, y, 0, UIntPtr.Zero);
            }
            else if (string.Equals(button, "double", StringComparison.OrdinalIgnoreCase))
            {
                mouse_event(MOUSEEVENTF_LEFTDOWN | MOUSEEVENTF_LEFTUP, x, y, 0, UIntPtr.Zero);
                mouse_event(MOUSEEVENTF_LEFTDOWN | MOUSEEVENTF_LEFTUP, x, y, 0, UIntPtr.Zero);
            }
            else
            {
                mouse_event(MOUSEEVENTF_LEFTDOWN, x, y, 0, UIntPtr.Zero);
                mouse_event(MOUSEEVENTF_LEFTUP, x, y, 0, UIntPtr.Zero);
            }
        });

        conn.On<string>("KeyText", (text) =>
        {
            if (!string.IsNullOrEmpty(text))
            {
                SendKeys.SendWait(text);
            }
        });

        await conn.StartAsync(ct);
        await conn.InvokeAsync("RegisterDesktopHelper", state.DeviceId, cert.Thumbprint, ct);

        await Task.Delay(Timeout.Infinite, ct);
    }

    private static (string Base64Jpeg, int Width, int Height) CapturePrimaryScreenJpegBase64(long quality)
    {
        var bounds = Screen.PrimaryScreen?.Bounds ?? new Rectangle(0, 0, 1920, 1080);
        using var bmp = new Bitmap(bounds.Width, bounds.Height);
        using (var g = Graphics.FromImage(bmp))
        {
            g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
        }

        var jpegCodec = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
        using var encParams = new EncoderParameters(1);
        encParams.Param[0] = new EncoderParameter(Encoder.Quality, quality);

        using var ms = new MemoryStream();
        bmp.Save(ms, jpegCodec, encParams);
        return (Convert.ToBase64String(ms.ToArray()), bounds.Width, bounds.Height);
    }
}
