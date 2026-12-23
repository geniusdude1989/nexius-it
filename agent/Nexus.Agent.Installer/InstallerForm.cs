using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;

namespace Nexus.Agent.Installer;

public sealed class InstallerForm : Form
{
    private int _step;
    private readonly Panel _contentPanel = new() { Dock = DockStyle.Fill, Padding = new Padding(24) };
    private readonly Panel _footerPanel = new() { Dock = DockStyle.Bottom, Height = 56, Padding = new Padding(16, 10, 16, 10) };
    private readonly Button _backBtn = new() { Text = "< Back", Width = 90, Height = 32 };
    private readonly Button _nextBtn = new() { Text = "Next >", Width = 100, Height = 32 };
    private readonly Button _cancelBtn = new() { Text = "Cancel", Width = 90, Height = 32 };

    private readonly TextBox _serverUrlBox = new() { Text = "http://100.112.248.82:5256", Width = 420 };
    private readonly TextBox _tokenBox = new() { Width = 420, PlaceholderText = "Paste Enrollment Token from NEXUS Dashboard" };
    private readonly TextBox _tailscaleKeyBox = new() { Width = 420, PlaceholderText = "Optional: Tailscale Auth Key (tskey-auth-...) for silent join" };
    private readonly CheckBox _installTailscaleBox = new()
    {
        Text = "Install Tailscale VPN (for remote branches without public server)",
        Checked = true,
        AutoSize = true
    };
    private readonly ProgressBar _progressBar = new() { Width = 440, Height = 22, Style = ProgressBarStyle.Marquee };
    private readonly TextBox _logBox = new()
    {
        Multiline = true,
        ReadOnly = true,
        ScrollBars = ScrollBars.Vertical,
        Width = 440,
        Height = 160,
        Font = new Font("Consolas", 9f)
    };

    public InstallerForm()
    {
        Text = "NEXUS IT Endpoint Agent Setup";
        Size = new Size(520, 400);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;

        _backBtn.Click += (_, _) => { if (_step > 0 && _step < 2) { _step--; RenderStep(); } };
        _nextBtn.Click += async (_, _) => await HandleNextAsync();
        _cancelBtn.Click += (_, _) => Close();

        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            FlowDirection = FlowDirection.LeftToRight,
            AutoSize = true
        };
        flow.Controls.AddRange(new Control[] { _backBtn, _nextBtn, _cancelBtn });
        _footerPanel.Controls.Add(flow);

        Controls.Add(_contentPanel);
        Controls.Add(_footerPanel);
        RenderStep();
    }

    private void RenderStep()
    {
        _contentPanel.Controls.Clear();

        if (_step == 0)
        {
            _backBtn.Enabled = false;
            _nextBtn.Text = "Next >";
            _nextBtn.Enabled = true;

            var title = new Label { Text = "Welcome to NEXUS IT Agent Setup", Font = new Font("Segoe UI", 14, FontStyle.Bold), AutoSize = true, Top = 10 };
            var desc = new Label
            {
                Text = "This wizard will install the NEXUS Endpoint Monitoring & Remote Support Agent as an automatic Windows Service.\n\nClick Next to configure your server connection.",
                AutoSize = false,
                Width = 440,
                Height = 100,
                Top = 55,
                Font = new Font("Segoe UI", 10)
            };
            _contentPanel.Controls.AddRange(new Control[] { title, desc });
        }
        else if (_step == 1)
        {
            _backBtn.Enabled = true;
            _nextBtn.Text = "Install";
            _nextBtn.Enabled = true;

            var title = new Label { Text = "Server & Connectivity Configuration", Font = new Font("Segoe UI", 12, FontStyle.Bold), AutoSize = true, Top = 6 };
            var lblUrl = new Label { Text = "NEXUS Server URL:", AutoSize = true, Top = 40 };
            _serverUrlBox.Top = 60;
            var lblTok = new Label { Text = "Enrollment Token:", AutoSize = true, Top = 94 };
            _tokenBox.Top = 114;
            _installTailscaleBox.Top = 152;
            var lblTsKey = new Label { Text = "Tailscale Auth Key (optional):", AutoSize = true, Top = 180 };
            _tailscaleKeyBox.Top = 200;

            _contentPanel.Controls.AddRange(new Control[] { title, lblUrl, _serverUrlBox, lblTok, _tokenBox, _installTailscaleBox, lblTsKey, _tailscaleKeyBox });
        }
        else if (_step == 2)
        {
            _backBtn.Enabled = false;
            _nextBtn.Enabled = false;
            _cancelBtn.Enabled = false;

            var title = new Label { Text = "Installing NEXUS Agent...", Font = new Font("Segoe UI", 12, FontStyle.Bold), AutoSize = true, Top = 6 };
            _progressBar.Top = 44;
            _logBox.Top = 78;
            _contentPanel.Controls.AddRange(new Control[] { title, _progressBar, _logBox });
        }
        else
        {
            _backBtn.Enabled = false;
            _nextBtn.Text = "Finish";
            _nextBtn.Enabled = true;
            _cancelBtn.Enabled = false;

            var title = new Label { Text = "Installation Complete", Font = new Font("Segoe UI", 14, FontStyle.Bold), AutoSize = true, Top = 10 };
            var desc = new Label
            {
                Text = "NEXUS Monitoring Agent is installed, enrolled, and running as a Windows Service.\n\nThis computer will appear in your NEXUS Dashboard within 30 seconds.",
                AutoSize = false,
                Width = 440,
                Height = 100,
                Top = 55,
                Font = new Font("Segoe UI", 10)
            };
            _contentPanel.Controls.AddRange(new Control[] { title, desc });
        }
    }

    private async Task HandleNextAsync()
    {
        if (_step == 0)
        {
            _step = 1;
            RenderStep();
        }
        else if (_step == 1)
        {
            if (string.IsNullOrWhiteSpace(_serverUrlBox.Text) || string.IsNullOrWhiteSpace(_tokenBox.Text))
            {
                MessageBox.Show("Please enter both the Server URL and Enrollment Token.", "NEXUS Setup", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            _step = 2;
            RenderStep();
            await RunInstallAsync();
        }
        else if (_step == 3)
        {
            Close();
        }
    }

    private async Task RunInstallAsync()
    {
        try
        {
            var installDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "NexusAgent");
            Log($"Extracting agent files to {installDir}...");
            Directory.CreateDirectory(installDir);

            await Task.Run(() =>
            {
                var asm = Assembly.GetExecutingAssembly();
                var resName = asm.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith("agent-payload.zip", StringComparison.OrdinalIgnoreCase))
                    ?? throw new InvalidOperationException("Embedded agent-payload.zip not found.");

                using var stream = asm.GetManifestResourceStream(resName)!;
                using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
                archive.ExtractToDirectory(installDir, overwriteFiles: true);
            });

            if (_installTailscaleBox.Checked)
            {
                Log("Checking Tailscale VPN...");
                var tsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Tailscale", "tailscale.exe");
                if (!File.Exists(tsPath))
                {
                    Log("Installing Tailscale via winget...");
                    await RunProcessAsync("winget", "install --id Tailscale.Tailscale --exact --accept-package-agreements --accept-source-agreements --silent");
                }
                if (File.Exists(tsPath))
                {
                    var tsKey = _tailscaleKeyBox.Text.Trim();
                    if (!string.IsNullOrEmpty(tsKey))
                    {
                        Log("Joining Tailscale silently using Auth Key...");
                        await RunProcessAsync(tsPath, $"up --auth-key=\"{tsKey}\" --unattended");
                    }
                    else
                    {
                        Log("Opening Tailscale sign-in...");
                        Process.Start(new ProcessStartInfo(tsPath, "up") { UseShellExecute = true });
                    }
                }
            }

            var agentExe = Path.Combine(installDir, "Nexus.Agent.Service.exe");
            Log("Enrolling device with NEXUS server...");
            var enrollExit = await RunProcessAsync(agentExe, $"--enroll --server \"{_serverUrlBox.Text.Trim()}\" --token \"{_tokenBox.Text.Trim()}\"");
            if (enrollExit != 0)
            {
                throw new InvalidOperationException($"Enrollment exited with code {enrollExit}. Check Server URL and Token.");
            }

            Log("Registering NexusMonitoringAgent Windows Service...");
            await RunProcessAsync("sc.exe", "stop NexusMonitoringAgent");
            await RunProcessAsync("sc.exe", "delete NexusMonitoringAgent");
            await RunProcessAsync("sc.exe", $"create NexusMonitoringAgent binPath= \"\\\"{agentExe}\\\"\" start= auto DisplayName= \"NEXUS Endpoint Monitoring Agent\"");
            await RunProcessAsync("sc.exe", "failure NexusMonitoringAgent reset= 86400 actions= restart/5000/restart/15000/restart/30000");
            var startExit = await RunProcessAsync("sc.exe", "start NexusMonitoringAgent");
            if (startExit != 0)
            {
                throw new InvalidOperationException($"Failed to start NexusMonitoringAgent service (exit {startExit}).");
            }

            Log("Success!");
            _step = 3;
            RenderStep();
        }
        catch (Exception ex)
        {
            Log($"ERROR: {ex.Message}");
            _progressBar.Style = ProgressBarStyle.Blocks;
            _cancelBtn.Enabled = true;
            _cancelBtn.Text = "Close";
            MessageBox.Show(ex.Message, "NEXUS Installation Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void Log(string msg)
    {
        if (InvokeRequired) { Invoke(() => Log(msg)); return; }
        _logBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}{Environment.NewLine}");
    }

    private static async Task<int> RunProcessAsync(string fileName, string args)
    {
        var psi = new ProcessStartInfo(fileName, args)
        {
            UseShellExecute = false,
            CreateNoWindow = true
        };
        using var proc = Process.Start(psi)!;
        await proc.WaitForExitAsync();
        return proc.ExitCode;
    }
}
