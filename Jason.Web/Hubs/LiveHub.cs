using Microsoft.AspNetCore.SignalR;

namespace Jason.Web.Hubs;

// Canal en tiempo real (SignalR) entre la Web y todos los navegadores abiertos.
// Los navegadores solo escuchan: los avisos salen del servidor con ILiveNotifier.
public class LiveHub : Hub
{
}
