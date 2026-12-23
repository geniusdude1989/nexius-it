using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Nexus.Api.Hubs;

[Authorize]
public sealed class NexusTelemetryHub : Hub
{
}
