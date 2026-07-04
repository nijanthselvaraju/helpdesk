using Microsoft.AspNetCore.Mvc;

namespace TicketingSystem.API.Controllers
{
    [ApiController]
    [Route("api/assets")]
    public class AssetController : ControllerBase
    {
        private readonly IWebHostEnvironment _env;

        public AssetController(IWebHostEnvironment env)
        {
            _env = env;
        }

        // POST: api/assets/upload/{assetName}
        // assetName: logo | login-bg | favicon
        [HttpPost("upload/{assetName}")]
        public async Task<IActionResult> Upload(string assetName, IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest(new { message = "No file provided" });

            // Validate allowed asset names
            var allowed = new[] { "logo", "login-bg", "favicon" };
            if (!allowed.Contains(assetName.ToLower()))
                return BadRequest(new { message = "Invalid asset name" });

            // Validate file type
            var ext = Path.GetExtension(file.FileName).ToLower();
            var allowedExts = new[] { ".png", ".jpg", ".jpeg", ".gif", ".svg", ".ico", ".webp" };
            if (!allowedExts.Contains(ext))
                return BadRequest(new { message = "Invalid file type. Allowed: png, jpg, jpeg, gif, svg, ico, webp" });

            // Favicon must be .ico or .png
            if (assetName == "favicon" && ext != ".ico" && ext != ".png")
                return BadRequest(new { message = "Favicon must be .ico or .png" });

            // Save to wwwroot/images/ in the UI project
            // API saves to its own wwwroot, UI will serve from its wwwroot
            var wwwroot = _env.WebRootPath
                ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");

            var imagesDir = Path.Combine(wwwroot, "images");
            Directory.CreateDirectory(imagesDir);

            // Use fixed filename per asset type so UI always knows the path
            var fileName = assetName switch
            {
                "logo" => $"logo{ext}",
                "login-bg" => $"login-bg{ext}",
                "favicon" => $"favicon{ext}",
                _ => $"{assetName}{ext}"
            };

            var filePath = Path.Combine(imagesDir, fileName);

            // Delete old files for this asset type (in case extension changed)
            foreach (var oldExt in allowedExts)
            {
                var oldFile = Path.Combine(imagesDir, $"{assetName}{oldExt}");
                if (System.IO.File.Exists(oldFile) && oldFile != filePath)
                    System.IO.File.Delete(oldFile);
            }

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            return Ok(new
            {
                message = $"{assetName} uploaded successfully",
                fileName,
                url = $"/images/{fileName}"
            });
        }

        // GET: api/assets/list
        [HttpGet("list")]
        public IActionResult List()
        {
            var wwwroot = _env.WebRootPath
                ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            var imagesDir = Path.Combine(wwwroot, "images");

            var assets = new Dictionary<string, string?>();
            var assetNames = new[] { "logo", "login-bg", "favicon" };
            var exts = new[] { ".png", ".jpg", ".jpeg", ".gif", ".svg", ".ico", ".webp" };

            foreach (var name in assetNames)
            {
                assets[name] = null;
                foreach (var ext in exts)
                {
                    var path = Path.Combine(imagesDir, $"{name}{ext}");
                    if (System.IO.File.Exists(path))
                    {
                        assets[name] = $"/images/{name}{ext}";
                        break;
                    }
                }
            }

            return Ok(assets);
        }

        // DELETE: api/assets/{assetName}
        [HttpDelete("{assetName}")]
        public IActionResult Delete(string assetName)
        {
            var wwwroot = _env.WebRootPath
                ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            var imagesDir = Path.Combine(wwwroot, "images");

            var exts = new[] { ".png", ".jpg", ".jpeg", ".gif", ".svg", ".ico", ".webp" };
            bool deleted = false;

            foreach (var ext in exts)
            {
                var path = Path.Combine(imagesDir, $"{assetName}{ext}");
                if (System.IO.File.Exists(path))
                {
                    System.IO.File.Delete(path);
                    deleted = true;
                }
            }

            return deleted
                ? Ok(new { message = $"{assetName} removed" })
                : NotFound(new { message = "Asset not found" });
        }
    }
}
