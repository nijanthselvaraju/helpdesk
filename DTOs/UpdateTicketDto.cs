using TicketingSystem.API.Models;

namespace TicketingSystem.API.DTOs
{
    public class UpdateTicketDto
    {
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public TicketStatus Status { get; set; }
        public Priority Priority { get; set; }
    }
}