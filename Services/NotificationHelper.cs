using TicketingSystem.Data;
using Microsoft.EntityFrameworkCore;

namespace TicketingSystem.API.Services;

public class NotificationHelper
{
    private readonly FcmService _fcm;
    private readonly AppDbContext _context;

    public NotificationHelper(FcmService fcm, AppDbContext context)
    {
        _fcm     = fcm;
        _context = context;
    }

    // Notify when ticket status changes
    public async Task NotifyTicketUpdatedAsync(int ticketId, string newStatus)
    {
        var ticket = await _context.Tickets
            .Include(t => t.CreatedBy)
            .Include(t => t.AssignedTo)
            .FirstOrDefaultAsync(t => t.Id == ticketId);

        if (ticket == null) return;

        var tokens = new List<string>();

        // Notify requester
        if (ticket.CreatedBy?.FcmToken != null)
            tokens.Add(ticket.CreatedBy.FcmToken);

        // Notify assigned agent
        if (ticket.AssignedTo?.FcmToken != null &&
            ticket.AssignedTo.FcmToken != ticket.CreatedBy?.FcmToken)
            tokens.Add(ticket.AssignedTo.FcmToken);

        await _fcm.SendToMultipleAsync(tokens,
            $"Ticket #{ticketId} {newStatus}",
            $"Ticket status changed to {newStatus}",
            ticketId);
    }

    // Notify when new comment added
    public async Task NotifyCommentAddedAsync(int ticketId, string commenterName)
    {
        var ticket = await _context.Tickets
            .Include(t => t.CreatedBy)
            .Include(t => t.AssignedTo)
            .FirstOrDefaultAsync(t => t.Id == ticketId);

        if (ticket == null) return;

        var tokens = new List<string>();

        if (ticket.CreatedBy?.FcmToken != null)
            tokens.Add(ticket.CreatedBy.FcmToken);

        if (ticket.AssignedTo?.FcmToken != null &&
            ticket.AssignedTo.FcmToken != ticket.CreatedBy?.FcmToken)
            tokens.Add(ticket.AssignedTo.FcmToken);

        await _fcm.SendToMultipleAsync(tokens,
            $"New comment on Ticket #{ticketId}",
            $"{commenterName} added a comment",
            ticketId);
    }

    // Notify agents when new ticket created
    public async Task NotifyNewTicketAsync(int ticketId, string title, int? assignedToUserId)
    {
        if (assignedToUserId == null) return;

        var agent = await _context.Users.FindAsync(assignedToUserId.Value);
        if (agent?.FcmToken == null) return;

        await _fcm.SendNotificationAsync(
            agent.FcmToken,
            "New Ticket Assigned",
            $"#{ticketId}: {title}",
            ticketId);
    }
}
