using HossamFullAuth .Services.Supplier;
using HossamFullAuth .Services.SupplierService;
using HossamFullAuth .Services.TypeOfService;
using HossamFullAuth .ViewModels.Supplier;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace HossamFullAuth .Controllers.Supplier
{
    public class SupplierController : Controller
    {
        private readonly ISupplierManagerServices supplierServices;
        private readonly ITypeOfServiceManagerService typeOfService;
        private readonly ISupplierServiceManagerService SupplierServiceManagerService;


        public SupplierController()
        {
            supplierServices = new SupplierManagerServices();
            typeOfService = new TypeOfServiceManagerService();
            SupplierServiceManagerService = new SupplierServiceManagerService();
        }
        // GET: Supplier
        //[Authorize]
        [HttpGet]
        public ActionResult Index()
        {
            return View(supplierServices.GetAllSuppliers());
        }

        [HttpGet]
        public ActionResult Create()
        {
            var listTypeOfServices = typeOfService.GetAllTypeOfService();
            ViewBag.listOfServices = new SelectList(listTypeOfServices, "Id", "Name", 1);
            return View();
        }

        [HttpPost]
        public void Create(CreateSupplierViewModel supplier)
        {
            
                var x = supplierServices.CreateNew(supplier);

                foreach (var item in supplier.SupplierServices)
                {
                    item.SupplierId = x.Id;
                }

                SupplierServiceManagerService.CreateList(supplier.SupplierServices.ToList());

            //return RedirectToAction("index");
        }

        [HttpGet]
        public ActionResult Edit(int id)
        {
            var listTypeOfServices = typeOfService.GetAllTypeOfService();
            ViewBag.listOfServices = new SelectList(listTypeOfServices, "Id", "Name", 1);
            return View(supplierServices.Get(id));

        }
        [HttpPost]
        public void Edit(EditSupplierViewModel supplier)
        {

            SupplierServiceManagerService.DeleteListForSupplier(supplier.Id);
            SupplierServiceManagerService.CreateList(supplier.SupplierServices.ToList());
            supplierServices.Edit(supplier);

            //return RedirectToAction("index");
        }

        public ActionResult Details(int id)
        {
            return View(supplierServices.Get(id));
        }

        [HttpGet]
        public ActionResult Delete(int id)
        {
            SupplierServiceManagerService.DeleteListForSupplier(id);
            supplierServices.Delete(id);
            return RedirectToAction("Index");
        }
    }
}