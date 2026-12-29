using Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Backend.Controllers;

[ApiController]
[Route("api/contact")]
public sealed class ContactController(ContactService service) : ControllerBase
{
    [AllowAnonymous]
    [EnableRateLimiting("contact")]
    [HttpPost]
    public async Task<IActionResult> Submit(ContactRequest request, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(request.Website)) return BadRequest(new { message = "Unable to submit enquiry." });
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Subject) || request.Message.Trim().Length < 10)
            return BadRequest(new { message = "Please complete all contact fields." });
        try { foreach (var value in new[] { request.Name, request.Email, request.Subject, request.Message }) System.Xml.XmlConvert.VerifyXmlChars(value); }
        catch (System.Xml.XmlException) { return BadRequest(new { message = "Please remove unsupported control characters." }); }
        var reference = await service.SubmitAsync(request, cancellationToken);
        return Ok(new { message = "Your enquiry has been received.", reference });
    }
}
