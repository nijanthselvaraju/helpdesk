using Microsoft.AspNetCore.SignalR;

namespace TicketingSystem.API.Hubs
{
    public class TicketHub : Hub
    {
        // Client calls this to join a group (e.g. their userId)
        public async Task JoinUserGroup(string userId)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"user_{userId}");
        }

        // Notify all connected clients when a ticket changes
        public async Task NotifyTicketUpdated(int ticketId)
        {
            await Clients.All.SendAsync("TicketUpdated", ticketId);
        }

        // Notify when a new comment is added
        public async Task NotifyCommentAdded(int ticketId)
        {
            await Clients.All.SendAsync("CommentAdded", ticketId);
        }
    }
}
