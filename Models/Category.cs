namespace TicketingSystem.API.Models
{
    public enum ApprovalType
    {
        NoApproval,
        BeforeWork,   // Pre-approval: approver must approve before technician starts
        AfterWork     // Post-approval: approver must approve after technician marks done
    }

    public class Category
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string? Description { get; set; }

        // Global fallback technician if no CategoryEntityAssignment exists
        public int AssignedUserId { get; set; }
        public User? AssignedUser { get; set; }

        // Global fallback approver if no CategoryEntityAssignment sets one
        public int? ApproverId { get; set; }
        public User? Approver { get; set; }

        // Approval workflow type
        public ApprovalType ApprovalType { get; set; } = ApprovalType.NoApproval;

        // Global active toggle — if false, hidden from all entities regardless of assignments
        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public List<CategoryEntityAssignment> EntityAssignments { get; set; } = new();
    }
}
