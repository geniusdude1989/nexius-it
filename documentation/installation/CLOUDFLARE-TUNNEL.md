# NEXUS Fixed Cloudflare Tunnel Setup (For Dynamic IPs / CGNAT / Multi-Branch)

Using a **Cloudflare Named Tunnel** gives NEXUS a permanent, fixed HTTPS domain (e.g., `https://nexus.yourdomain.com`) without needing a fixed ISP IP or opening inbound router ports.

## How It Works
- **El Gouna / Remote PCs** connect outbound to `https://nexus.yourdomain.com` over TLS 1.3.
- **Cryptographic Device Auth:** Because Cloudflare terminates TLS at the edge, the NEXUS Agent signs every request with its DPAPI-protected ECDSA P-256 private key (`X-Nexus-Device-Id`, `X-Nexus-Cert-Thumbprint`, `X-Nexus-Timestamp`, `X-Nexus-Signature`), verified by `RequireDeviceCertificateAttribute`.
- **Admin Dashboard & Mobile PWA:** Served at `https://nexus.yourdomain.com` from any IP.

## Setup (Run Once on the Server PC)
1. Ensure your domain's DNS is managed on Cloudflare.
2. Open PowerShell as Administrator and run:
   ```powershell
   .\deployment\cloudflare\Setup-CloudflareTunnel.ps1 -Hostname "nexus.yourdomain.com"
   ```
3. In `frontend/nexus-dashboard/.env.production` (or `.env.local`), set:
   ```env
   VITE_API_URL=https://nexus.yourdomain.com
   ```
   and add `"https://nexus.yourdomain.com"` to `Cors:AllowedOrigins` in `backend/Nexus.Api/appsettings.json`.
4. On the **El Gouna PC**, enroll the agent with:
   ```powershell
   .\Install-NexusAgent.ps1 -ServerUrl "https://nexus.yourdomain.com" -EnrollmentToken "YOUR_TOKEN" -SourceBinDir ".\publish-agent"
   ```
