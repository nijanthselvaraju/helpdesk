using Microsoft.AspNetCore.Mvc;
using TicketingSystem.Data;

namespace TicketingSystem.API.Controllers
{
    [ApiController]
    [Route("api/attachments")]
    public class AttachmentController : ControllerBase
    {
        private readonly IWebHostEnvironment _env;

        public AttachmentController(IWebHostEnvironment env)
        {
            _env = env;
        }

        // POST: api/attachments/upload
        [HttpPost("upload")]
        public async Task<IActionResult> Upload(IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest(new { message = "No file provided" });

            // Max 10MB
            if (file.Length > 10 * 1024 * 1024)
                return BadRequest(new { message = "File too large. Maximum 10MB allowed." });

            var allowedExts = new[] { ".png", ".jpg", ".jpeg", ".gif", ".webp", ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".txt" };
            var ext = Path.GetExtension(file.FileName).ToLower();

            if (!allowedExts.Contains(ext))
                return BadRequest(new { message = "File type not allowed." });

            var wwwroot = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            var uploadDir = Path.Combine(wwwroot, "attachments");
            Directory.CreateDirectory(uploadDir);

            // Unique filename
            var uniqueName = $"{Guid.NewGuid()}{ext}";
            var filePath = Path.Combine(uploadDir, uniqueName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            var isImage = new[] { ".png", ".jpg", ".jpeg", ".gif", ".webp" }.Contains(ext);

            return Ok(new
            {
                fileName = file.FileName,
                uniqueName,
                url = $"/attachments/{uniqueName}",
                isImage,
                size = file.Length,
                ext
            });
        }
    }
}
