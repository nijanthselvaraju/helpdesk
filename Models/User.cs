namespace TicketingSystem.API.Models
{
    public class User
    {
        public int Id { get; set; }
        public string EmployeeCode { get; set; } = "";
        public string Username { get; set; } = "";
        public string Email { get; set; } = "";
        public string PasswordHash { get; set; } = "";
        public string FirstName { get; set; } = "";
        public string LastName { get; set; } = "";
        public string? PhoneNumber { get; set; }
        public string? FcmToken { get; set; }
        public int? EntityId { get; set; }
        public Entity? Entity { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime? LastLogin { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public List<UserRole> UserRoles { get; set; } = new();
        public List<Ticket> CreatedTickets { get; set; } = new();
    }
}
