using HossamFullAuth.Services.Cheques;
using HossamFullAuth.ViewModels.Cheque;
using Microsoft.AspNetCore.Mvc;

namespace HossamFullAuth.Controllers.Cheque;

[Authorize(Roles = RoleName.All)]
public class ChequeController : Controller
{
    private readonly IChequeManagerService _chequeManagerService;

    public ChequeController(IChequeManagerService chequeManagerService)
    {
        _chequeManagerService = chequeManagerService;
    }

    [HttpGet]
    public ActionResult Index()
    {
        return View(_chequeManagerService.GetIndexPage(DateTime.Now));
    }

    [HttpGet]
    public ActionResult Details(int id)
    {
        var cheque = _chequeManagerService.Get(id);
        return cheque == null ? NotFound() : View(cheque);
    }

    [HttpGet]
    public ActionResult Create()
    {
        return View(new CreateChequeViewModel { ReceivedDate = DateTime.Today });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public ActionResult Create(CreateChequeViewModel viewModel)
    {
        if (ModelState.IsValid)
        {
            var chequeId = _chequeManagerService.Create(viewModel);
            if (chequeId.HasValue)
            {
                return RedirectToAction(nameof(Details), new { id = chequeId.Value });
            }

            ModelState.AddModelError(string.Empty, "The cheque could not be saved. Please try again.");
        }

        return View(viewModel);
    }

    [HttpGet]
    public ActionResult Edit(int id)
    {
        var cheque = _chequeManagerService.Get(id);
        return cheque == null ? NotFound() : View(cheque);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public ActionResult Edit(ViewChequeViewModel viewModel)
    {
        if (ModelState.IsValid)
        {
            if (_chequeManagerService.Edit(viewModel))
            {
                return RedirectToAction(nameof(Details), new { id = viewModel.Id });
            }

            return NotFound();
        }

        return View(viewModel);
    }
}
