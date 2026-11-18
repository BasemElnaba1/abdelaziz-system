using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Request;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace HossamFullAuth.Controllers.Request;

[Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("RequestConversation")]
public sealed class RequestConversationController(IServiceRequestWorkflowService workflow) : Controller
{
    [HttpPost("{id:int}/Message"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Message(int id, Guid version, string text, bool internalOnly, IFormFile? attachment) =>
        Result(await workflow.MessageAsync(id, version, text, internalOnly, attachment, HttpContext.RequestAborted), id);
    [HttpPost("{id:int}/Priority"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Priority(int id, Guid version, RequestPriority priority) =>
        Result(await workflow.ChangePriorityAsync(id, version, priority, HttpContext.RequestAborted), id);
    [HttpPost("{id:int}/Reopen"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Reopen(int id, Guid version, string reason) =>
        Result(await workflow.ReopenAsync(id, version, reason, HttpContext.RequestAborted), id);
    [HttpPost("{id:int}/RejectCost"), ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectCost(int id, Guid version, string reason) =>
        Result(await workflow.RejectCostAsync(id, version, reason, HttpContext.RequestAborted), id);
    [HttpGet("{id:int}/Attachment/{eventId:int}")]
    public async Task<IActionResult> Attachment(int id, int eventId)
    {
        var file = await workflow.EventAttachmentAsync(id, eventId, HttpContext.RequestAborted);
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return file == null ? NotFound() : File(file.Stream, file.ContentType, file.FileName);
    }
    private IActionResult Result(HossamFullAuth.ViewModels.Request.RequestWorkflowResult result, int id)
    {
        if (result.NotFound) return NotFound();
        if (!result.Succeeded) return UnprocessableEntity(result.Error);
        if (User.IsInRole(HossamFullAuth.Security.ApplicationRoles.Supplier)) return RedirectToAction("Details", "SupplierPortal", new { id });
        if (User.IsInRole(HossamFullAuth.Security.ApplicationRoles.Admin) || User.IsInRole(HossamFullAuth.Security.ApplicationRoles.Employee)) return RedirectToAction("Review", "RequestQueue", new { id });
        return RedirectToAction("Details", "TenantRequest", new { id });
    }
}
