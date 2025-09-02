//using Microsoft.AspNetCore.SignalR;
//using TaskProjectManagement.Api.DTOs.Notification;
//using TaskProjectManagement.Api.Hubs;
//using TaskProjectManagement.Api.Services.Interfaces;

//namespace TaskProjectManagement.Api.Services;

//public class NotificationService(IHubContext<NotificationHub> hub) : INotificationService
//{
//    private readonly IHubContext<NotificationHub> _hub = hub;

//    public async Task TriggerAsync(NotificationTriggerDto dto)
//    {
//        // Broadcast to a specific user group or all
//        await _hub.Clients.All.SendAsync("receiveNotification", new { dto.UserId, dto.Message, At = DateTime.UtcNow });
//    }
//}

using Microsoft.AspNetCore.SignalR;
using TaskProjectManagement.Api.DTOs.Notification;
using TaskProjectManagement.Api.Hubs;
using TaskProjectManagement.Api.Services.Interfaces;

namespace TaskProjectManagement.Api.Services
{
    public class NotificationService : INotificationService
    {
        private readonly IHubContext<NotificationHub> _hub;
        public NotificationService(IHubContext<NotificationHub> hub) => _hub = hub;

        public async Task TriggerAsync(NotificationTriggerDto dto)
        {
            var payload = new { dto.UserId, dto.Message, At = DateTime.UtcNow };

            if (dto.UserId > 0)
            {
                // Default SignalR user-id is ClaimTypes.NameIdentifier; your JWT sets this to user.Id
                await _hub.Clients.User(dto.UserId.ToString()).SendAsync("receiveNotification", payload);
            }
            else
            {
                await _hub.Clients.All.SendAsync("receiveNotification", payload);
            }
        }
    }
}
