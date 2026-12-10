using System.Text;
using Microsoft.AspNetCore.Mvc;

namespace ModInventory;

[ApiController]
[Route("modinventory/api/updater")]
public class UpdaterController(InventoryService inventoryService, UpdaterService updaterService) : ControllerBase
{
    [HttpGet]
    public IActionResult Get([FromQuery] string? token)
    {
        if (!inventoryService.IsAuthorized(Request.Headers[InventoryService.TokenHeader].FirstOrDefault() ?? token))
        {
            return Unauthorized("Invalid or missing ModInventory token.");
        }

        if (!updaterService.IsConfigured)
        {
            return NotFound("publicAddress is not configured on the host.");
        }

        var bytes = new UTF8Encoding(false).GetBytes(updaterService.Generate());
        return File(bytes, "application/octet-stream", UpdaterService.FileName);
    }
}
