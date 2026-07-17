namespace TicketingSystem.API.Models
{
    public class Ticket
    {
        public int Id { get; set; }
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public string Status { get; set; } = "Open";
        public string Priority { get; set; } = "Low";

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }

        // Category determines auto-assignment
        public int? CategoryId { get; set; }
        public Category? Category { get; set; }

        // Who raised the ticket
        public int? CreatedByUserId { get; set; }
        public User? CreatedBy { get; set; }

        // Who is solving the ticket (technician) - auto-set from category, can be reassigned
        public int? AssignedToUserId { get; set; }
        public User? AssignedTo { get; set; }

        public List<TicketComment> Comments { get; set; } = new();
        public List<TicketAttachment> Attachments { get; set; } = new();
    }
}