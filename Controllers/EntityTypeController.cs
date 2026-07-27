using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TicketingSystem.API.Models;
using TicketingSystem.Data;

namespace TicketingSystem.API.Controllers
{
    [ApiController]
    [Route("api/entitytype")]
    public class EntityTypeController : ControllerBase
    {
        private readonly AppDbContext _db;
        public EntityTypeController(AppDbContext db) => _db = db;

        // GET api/entitytype
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var types = await _db.EntityTypes
                .OrderBy(t => t.Name)
                .Select(t => new { t.Id, t.Name, t.IsActive, t.CreatedAt })
                .ToListAsync();
            return Ok(types);
        }

        // POST api/entitytype
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] EntityTypeUpsertDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name))
                return BadRequest(new { message = "Name is required" });

            if (await _db.EntityTypes.AnyAsync(t => t.Name == dto.Name.Trim()))
                return BadRequest(new { message = "This entity type already exists" });

            var et = new EntityType { Name = dto.Name.Trim(), IsActive = true, CreatedAt = DateTime.UtcNow };
            _db.EntityTypes.Add(et);
            await _db.SaveChangesAsync();
            return Ok(new { message = "Entity type created", et.Id });
        }

        // PUT api/entitytype/5
        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, [FromBody] EntityTypeUpsertDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name))
                return BadRequest(new { message = "Name is required" });

            var et = await _db.EntityTypes.FindAsync(id);
            if (et == null) return NotFound(new { message = "Entity type not found" });

            if (await _db.EntityTypes.AnyAsync(t => t.Name == dto.Name.Trim() && t.Id != id))
                return BadRequest(new { message = "This entity type already exists" });

            et.Name = dto.Name.Trim();
            await _db.SaveChangesAsync();
            return Ok(new { message = "Entity type updated" });
        }

        // PATCH api/entitytype/5/status
        [HttpPatch("{id}/status")]
        public async Task<IActionResult> ToggleStatus(int id, [FromBody] EntityTypeStatusDto dto)
        {
            var et = await _db.EntityTypes.FindAsync(id);
            if (et == null) return NotFound(new { message = "Entity type not found" });
            et.IsActive = dto.IsActive;
            await _db.SaveChangesAsync();
            return Ok(new { message = dto.IsActive ? "Activated" : "Deactivated" });
        }
    }

    public class EntityTypeUpsertDto { public string Name { get; set; } = ""; }
    public class EntityTypeStatusDto { public bool IsActive { get; set; } }
}
