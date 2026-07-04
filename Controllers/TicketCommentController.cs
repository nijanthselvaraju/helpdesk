using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TicketingSystem.API.Models;
using TicketingSystem.Data;

namespace TicketingSystem.API.Controllers
{
    [ApiController]
    [Route("api/ticket/{ticketId}/comments")]
    public class TicketCommentController : ControllerBase
    {
        private readonly AppDbContext _context;

        public TicketCommentController(AppDbContext context)
        {
            _context = context;
        }

        // GET: api/ticket/5/comments
        [HttpGet]
        public async Task<IActionResult> GetComments(int ticketId)
        {
            var ticket = await _context.Tickets.FindAsync(ticketId);
            if (ticket == null)
                return NotFound("Ticket not found");

            var comments = await _context.TicketComments
                .Include(c => c.User)
                .Where(c => c.TicketId == ticketId)
                .OrderBy(c => c.CreatedAt)
                .Select(c => new
                {
                    c.Id,
                    c.TicketId,
                    c.Message,
                    c.CreatedAt,
                    UserId = c.UserId,
                    UserName = c.User != null ? $"{c.User.FirstName} {c.User.LastName}" : "Unknown",
                    UserEmail = c.User != null ? c.User.Email : ""
                })
                .ToListAsync();

            return Ok(comments);
        }

        // POST: api/ticket/5/comments
        [HttpPost]
        public async Task<IActionResult> AddComment(int ticketId, [FromBody] CreateCommentDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Message))
                return BadRequest(new { message = "Message cannot be empty" });

            var ticket = await _context.Tickets.FindAsync(ticketId);
            if (ticket == null)
                return NotFound("Ticket not found");

            if (ticket.Status == "Closed")
                return BadRequest(new { message = "Cannot comment on a closed ticket" });

            var user = await _context.Users.FindAsync(dto.UserId);
            if (user == null)
                return BadRequest(new { message = "Invalid user" });

            var comment = new TicketComment
            {
                TicketId = ticketId,
                UserId = dto.UserId,
                Message = dto.Message,
                CreatedAt = DateTime.UtcNow
            };

            _context.TicketComments.Add(comment);
            ticket.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            return Ok(new
            {
                comment.Id,
                comment.TicketId,
                comment.Message,
                comment.CreatedAt,
                UserId = user.Id,
                UserName = $"{user.FirstName} {user.LastName}",
                UserEmail = user.Email
            });
        }

        // DELETE: api/ticket/5/comments/3
        [HttpDelete("{commentId}")]
        public async Task<IActionResult> DeleteComment(int ticketId, int commentId)
        {
            var comment = await _context.TicketComments
                .FirstOrDefaultAsync(c => c.Id == commentId && c.TicketId == ticketId);

            if (comment == null)
                return NotFound("Comment not found");

            _context.TicketComments.Remove(comment);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Comment deleted" });
        }
    }

    public class CreateCommentDto
    {
        public int UserId { get; set; }
        public string Message { get; set; } = "";
    }
}
