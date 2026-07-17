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
        public List<TicketAttachmentDto> Attachments { get; set; } = new();
    }

    public class TicketAttachmentDto
    {
        public string FileName { get; set; } = "";
        public string Url { get; set; } = "";
        public bool IsImage { get; set; }
    }
}