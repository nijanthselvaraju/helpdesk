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

        // Stored as JSON string: [{fileName, url, isImage}]
        public string? AttachmentsJson { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
