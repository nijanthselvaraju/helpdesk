namespace TicketingSystem.API.Models
{
    /// <summary>
    /// Maps a Category to an Entity with a specific technician and optional approver.
    /// Controls visibility, auto-assignment, and approval workflow per entity.
    /// </summary>
    public class CategoryEntityAssignment
    {
        public int Id { get; set; }

        public int CategoryId { get; set; }
        public Category? Category { get; set; }

        public int EntityId { get; set; }
        public Entity? Entity { get; set; }

        // Technician auto-assigned when a ticket is raised in this Category+Entity combo
        public int AssignedUserId { get; set; }
        public User? AssignedUser { get; set; }

        // Approver for this Category+Entity (nullable — falls back to Category default)
        public int? ApproverId { get; set; }
        public User? Approver { get; set; }

        // Whether this category is visible/available for this entity
        public bool IsActive { get; set; } = true;

        // Auto-close timeout in days when approval is pending (0 = disabled)
        public int AutoCloseAfterDays { get; set; } = 0;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }
    }
}
