using TicketingSystem.Data;
using Microsoft.EntityFrameworkCore;

namespace TicketingSystem.API.Services;

public class NotificationHelper
{
    private readonly FcmService _fcm;
    private readonly AppDbContext _context;

    public NotificationHelper(FcmService fcm, AppDbContext context)
    {
        _fcm = fcm;
        _context = context;
    }

    public async Task NotifyTicketUpdatedAsync(int ticketId, string newStatus)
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
            $"Ticket #{ticketId} {newStatus}",
            $"Ticket status changed to {newStatus}",
            ticketId);
    }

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

    // Notify approver when ticket is pending their approval
    public async Task NotifyApprovalRequiredAsync(int ticketId, string title, int? approverUserId)
    {
        if (approverUserId == null) return;

        var approver = await _context.Users.FindAsync(approverUserId.Value);
        if (approver?.FcmToken == null) return;

        await _fcm.SendNotificationAsync(
            approver.FcmToken,
            "Approval Required",
            $"#{ticketId}: {title} is awaiting your approval",
            ticketId);
    }

    // Notify technician when approval is rejected
    public async Task NotifyApprovalRejectedAsync(int ticketId, string title, int? technicianUserId)
    {
        if (technicianUserId == null) return;

        var technician = await _context.Users.FindAsync(technicianUserId.Value);
        if (technician?.FcmToken == null) return;

        await _fcm.SendNotificationAsync(
            technician.FcmToken,
            "Approval Rejected",
            $"#{ticketId}: {title} was rejected — please review and resubmit",
            ticketId);
    }
}
