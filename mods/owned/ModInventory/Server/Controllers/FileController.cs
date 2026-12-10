using Microsoft.AspNetCore.Mvc;

namespace ModInventory;

[ApiController]
[Route("modinventory/api/file")]
public class FileController(InventoryService inventoryService) : ControllerBase
{
    [HttpGet]
    public IActionResult Get([FromQuery] string path, [FromQuery] string? token)
    {
        if (!inventoryService.IsAuthorized(Request.Headers[InventoryService.TokenHeader].FirstOrDefault() ?? token))
        {
            return Unauthorized("Invalid or missing ModInventory token.");
        }

        if (string.IsNullOrWhiteSpace(path))
        {
            return BadRequest("Missing path.");
        }

        var (ok, absolute, error) = inventoryService.ResolveAllowedFile(path);
        if (!ok || absolute is null)
        {
            return error == "File not found." ? NotFound(error) : BadRequest(error ?? "Invalid path.");
        }

        return PhysicalFile(absolute, "application/octet-stream", enableRangeProcessing: true);
    }
}
