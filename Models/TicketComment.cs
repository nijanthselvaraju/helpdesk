namespace TicketingSystem.API.Models
{
    public class TicketComment
    {
        public int Id { get; set; }
        public int TicketId { get; set; }
        public Ticket? Ticket { get; set; }

        public int UserId { get; set; }
        public User? User { get; set; }

        public string Message { get; set; } = "";

        // Attachments stored as JSON string (existing pattern)
        public string? AttachmentsJson { get; set; }

        // True for auto-generated approval/rejection/status messages
        // Displayed as a centre-aligned system pill in the conversation thread
        public bool IsSystemMessage { get; set; } = false;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
