using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TicketingSystem.API.Models;
using TicketingSystem.Data;

namespace TicketingSystem.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class CategoryController : ControllerBase
    {
        private readonly AppDbContext _context;

        public CategoryController(AppDbContext context)
        {
            _context = context;
        }

        // GET: api/category
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var categories = await _context.Categories
                .Include(c => c.AssignedUser)
                .Select(c => new
                {
                    c.Id,
                    c.Name,
                    c.Description,
                    c.AssignedUserId,
                    AssignedUserName = c.AssignedUser != null
                        ? $"{c.AssignedUser.FirstName} {c.AssignedUser.LastName}"
                        : null,
                    AssignedUserEmail = c.AssignedUser != null ? c.AssignedUser.Email : null,
                    TicketCount = _context.Tickets.Count(t => t.CategoryId == c.Id)
                })
                .ToListAsync();

            return Ok(categories);
        }

        // GET: api/category/5
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var category = await _context.Categories.FindAsync(id);
            if (category == null)
                return NotFound();

            return Ok(category);
        }

        // POST: api/category
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateCategoryDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name))
                return BadRequest(new { message = "Category name is required" });

            var assignedUser = await _context.Users.FindAsync(dto.AssignedUserId);
            if (assignedUser == null)
                return BadRequest(new { message = "Assigned user not found" });

            var category = new Category
            {
                Name = dto.Name,
                Description = dto.Description,
                AssignedUserId = dto.AssignedUserId,
                CreatedAt = DateTime.UtcNow
            };

            _context.Categories.Add(category);
            await _context.SaveChangesAsync();

            return Ok(category);
        }

        // PUT: api/category/5
        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, [FromBody] CreateCategoryDto dto)
        {
            var category = await _context.Categories.FindAsync(id);
            if (category == null)
                return NotFound();

            var assignedUser = await _context.Users.FindAsync(dto.AssignedUserId);
            if (assignedUser == null)
                return BadRequest(new { message = "Assigned user not found" });

            category.Name = dto.Name;
            category.Description = dto.Description;
            category.AssignedUserId = dto.AssignedUserId;

            await _context.SaveChangesAsync();

            return Ok(category);
        }

        // DELETE: api/category/5
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            var category = await _context.Categories.FindAsync(id);
            if (category == null)
                return NotFound();

            var hasTickets = await _context.Tickets.AnyAsync(t => t.CategoryId == id);
            if (hasTickets)
                return BadRequest(new { message = "Cannot delete category with existing tickets" });

            _context.Categories.Remove(category);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Category deleted" });
        }
    }

    public class CreateCategoryDto
    {
        public string Name { get; set; } = "";
        public string? Description { get; set; }
        public int AssignedUserId { get; set; }
    }
}
