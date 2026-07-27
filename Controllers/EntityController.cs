using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TicketingSystem.API.Models;
using TicketingSystem.Data;

namespace TicketingSystem.API.Controllers
{
    [ApiController]
    [Route("api/entity")]
    public class EntityController : ControllerBase
    {
        private readonly AppDbContext _db;

        public EntityController(AppDbContext db)
        {
            _db = db;
        }

        // GET api/entity
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var entities = await _db.Entities
                .OrderBy(e => e.EntityType)
                .ThenBy(e => e.Name)
                .Select(e => new
                {
                    e.Id,
                    e.EntityType,
                    e.Name,
                    e.EntityCode,
                    e.IsActive,
                    e.CreatedAt
                })
                .ToListAsync();

            return Ok(entities);
        }

        // GET api/entity/{id}
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var entity = await _db.Entities.FindAsync(id);
            if (entity == null)
                return NotFound(new { message = "Entity not found" });

            return Ok(entity);
        }

        // POST api/entity
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] EntityUpsertDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name))
                return BadRequest(new { message = "Name is required" });
            if (string.IsNullOrWhiteSpace(dto.EntityType))
                return BadRequest(new { message = "Entity Type is required" });
            if (string.IsNullOrWhiteSpace(dto.EntityCode))
                return BadRequest(new { message = "Entity Code is required" });

            var nameExists = await _db.Entities.AnyAsync(e => e.Name == dto.Name.Trim());
            if (nameExists)
                return BadRequest(new { message = "An entity with this name already exists" });

            var codeExists = await _db.Entities.AnyAsync(e => e.EntityCode == dto.EntityCode.Trim().ToUpper());
            if (codeExists)
                return BadRequest(new { message = "An entity with this code already exists" });

            var entity = new Entity
            {
                EntityType = dto.EntityType.Trim(),
                Name = dto.Name.Trim(),
                EntityCode = dto.EntityCode.Trim().ToUpper(),
                IsActive = dto.IsActive,
                CreatedAt = DateTime.UtcNow
            };

            _db.Entities.Add(entity);
            await _db.SaveChangesAsync();

            return Ok(new { message = "Entity created", entity.Id });
        }

        // PUT api/entity/{id}
        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, [FromBody] EntityUpsertDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name))
                return BadRequest(new { message = "Name is required" });
            if (string.IsNullOrWhiteSpace(dto.EntityType))
                return BadRequest(new { message = "Entity Type is required" });
            if (string.IsNullOrWhiteSpace(dto.EntityCode))
                return BadRequest(new { message = "Entity Code is required" });

            var entity = await _db.Entities.FindAsync(id);
            if (entity == null)
                return NotFound(new { message = "Entity not found" });

            var nameDup = await _db.Entities.AnyAsync(e => e.Name == dto.Name.Trim() && e.Id != id);
            if (nameDup)
                return BadRequest(new { message = "An entity with this name already exists" });

            var codeDup = await _db.Entities.AnyAsync(e => e.EntityCode == dto.EntityCode.Trim().ToUpper() && e.Id != id);
            if (codeDup)
                return BadRequest(new { message = "An entity with this code already exists" });

            entity.EntityType = dto.EntityType.Trim();
            entity.Name = dto.Name.Trim();
            entity.EntityCode = dto.EntityCode.Trim().ToUpper();
            entity.IsActive = dto.IsActive;

            await _db.SaveChangesAsync();

            return Ok(new { message = "Entity updated" });
        }

        // DELETE api/entity/{id}
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            var entity = await _db.Entities.FindAsync(id);
            if (entity == null)
                return NotFound(new { message = "Entity not found" });

            _db.Entities.Remove(entity);
            await _db.SaveChangesAsync();

            return Ok(new { message = "Entity deleted" });
        }
    }

    public class EntityUpsertDto
    {
        public string EntityType { get; set; } = "";
        public string Name { get; set; } = "";
        public string EntityCode { get; set; } = "";
        public bool IsActive { get; set; } = true;
    }
}
