namespace TicketingSystem.API.Models
{
    public enum ApprovalStatus
    {
        NotRequired,
        Approved,
        Rejected,
        NotApproved
    }

    public class Ticket
    {
        public int Id { get; set; }
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";

        public string Status { get; set; } = TicketStatus.Open.ToString();
        public string Priority { get; set; } = Models.Priority.Low.ToString();
        public string ApprovalStatus { get; set; } = Models.ApprovalStatus.NotRequired.ToString();
        public string ApprovalType { get; set; } = Models.ApprovalType.NoApproval.ToString();

        // Who approved or rejected
        public int? ApprovedByUserId { get; set; }
        public User? ApprovedBy { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }

        public int? CategoryId { get; set; }
        public Category? Category { get; set; }

        // Entity copied from requester at creation time
        public int? EntityId { get; set; }
        public Entity? Entity { get; set; }

        public int? CreatedByUserId { get; set; }
        public User? CreatedBy { get; set; }

        public int? AssignedToUserId { get; set; }
        public User? AssignedTo { get; set; }

        // Approver snapshot — copied from CategoryEntityAssignment at creation
        public int? ApproverUserId { get; set; }
        public User? Approver { get; set; }

        public List<TicketComment> Comments { get; set; } = new();
        public List<TicketAttachment> Attachments { get; set; } = new();
    }
}
