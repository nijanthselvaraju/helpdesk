namespace TicketingSystem.API.Models
{
    public class Entity
    {
        public int Id { get; set; }
        public string EntityType { get; set; } = "";
        public string Name { get; set; } = "";
        public string EntityCode { get; set; } = "";
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
