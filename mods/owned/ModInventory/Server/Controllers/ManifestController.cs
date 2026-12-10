using Microsoft.AspNetCore.Mvc;

namespace ModInventory;

[ApiController]
[Route("modinventory/api/manifest")]
public class ManifestController(InventoryService inventoryService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] string? token, CancellationToken cancellationToken)
    {
        if (!inventoryService.IsAuthorized(Request.Headers[InventoryService.TokenHeader].FirstOrDefault() ?? token))
        {
            return Unauthorized("Invalid or missing ModInventory token.");
        }

        try
        {
            var (manifest, _) = await inventoryService.BuildManifestAsync(cancellationToken);
            return Ok(manifest);
        }
        catch (OperationCanceledException)
        {
            return StatusCode(499);
        }
        catch (Exception ex)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, ex.Message);
        }
    }
}
