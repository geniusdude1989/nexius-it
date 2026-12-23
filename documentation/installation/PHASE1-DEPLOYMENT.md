# NEXUS IT Infrastructure Manager — Phase 1 Deployment Guide

## 1. Central Windows Server Setup
1. Install **.NET 8 Hosting Bundle** and **PostgreSQL 16/17/19** on Windows Server.
2. Create database `nexus_it` and apply migrations:
   ```powershell
   dotnet ef database update --project backend/Nexus.Infrastructure --startup-project backend/Nexus.Api
   ```
3. Configure `appsettings.Production.json` with a strong 64-byte `Jwt:SigningKey`, PostgreSQL `ConnectionStrings:NexusDb`, and `Cors:AllowedOrigins` (`https://nexus.yourdomain.com`).
4. Run `deployment/windows-server/Install-NexusServer.ps1`.
5. Configure **OPNsense** to forward external **HTTPS (`443`)** from your Static Public IP to your Windows Server reverse proxy (IIS/YARP) with a valid Let's Encrypt certificate.

## 2. First Login & Security Hardening
1. Sign in as `admin` (bootstrap password from `NEXUS_BOOTSTRAP_ADMIN_PASSWORD` or `NexusAdmin!2026`).
2. Change the password immediately and enable **TOTP MFA** via `POST /api/v1/auth/mfa/setup` and `/mfa/confirm`.
3. Create branch-scoped or role-specific accounts (`NETWORK_ADMINISTRATOR`, `IT_TECHNICIAN`, `SECURITY_ADMINISTRATOR`, `AUDITOR`).

## 3. Mobile Access (PWA)
- Open `https://nexus.yourdomain.com` on iOS Safari or Android Chrome and select **Add to Home Screen** to install NEXUS as a standalone mobile app.

## 4. Windows Endpoint Agent Rollout
1. Generate an enrollment token from **Assets -> Generate Agent Enrollment Token**.
2. Publish `agent/Nexus.Agent.Service` (`dotnet publish -c Release -r win-x64 --self-contained`) and deploy via `deployment/windows-agent/Install-NexusAgent.ps1`.
