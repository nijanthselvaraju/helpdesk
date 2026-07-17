namespace TicketingSystem.API.Models
{
    public class TicketAttachment
    {
        public int Id { get; set; }
        public int TicketId { get; set; }
        public Ticket? Ticket { get; set; }
        public string FileName { get; set; } = "";
        public string Url { get; set; } = "";
        public bool IsImage { get; set; }
        public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
    }
}
