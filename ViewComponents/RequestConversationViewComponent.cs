using HossamFullAuth.Services.Request;
using Microsoft.AspNetCore.Mvc;
namespace HossamFullAuth.ViewComponents;
public sealed class RequestConversationViewComponent(IServiceRequestWorkflowService workflow) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(int id, Guid version)
    {
        var events = await workflow.EventsAsync(id, HttpContext.RequestAborted);
        ViewData["RequestId"] = id; ViewData["Version"] = version;
        return View(events ?? []);
    }
}
