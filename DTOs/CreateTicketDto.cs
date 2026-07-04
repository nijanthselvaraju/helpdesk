using TicketingSystem.API.Models;

namespace TicketingSystem.API.DTOs
{
    public class CreateTicketDto
    {
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public TicketStatus Status { get; set; } = TicketStatus.Open;
        public Priority Priority { get; set; } = Priority.Low;
        public int? CreatedByUserId { get; set; }
        public int? CategoryId { get; set; }
    }
}