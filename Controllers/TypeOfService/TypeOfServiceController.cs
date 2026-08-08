using HossamFullAuth .Models.Entities;
using HossamFullAuth .Services.SupplierService;
using HossamFullAuth .Services.TypeOfService;
using HossamFullAuth .ViewModels.TypeOfService;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using Microsoft.AspNetCore.Mvc; 

namespace HossamFullAuth .Controllers.TypeOfSupplier
{
    public class TypeOfServiceController : Controller
    {
        private readonly ITypeOfServiceManagerService _TypeOfService;
        private readonly ISupplierServiceManagerService SupplierServiceManagerService;


        public TypeOfServiceController()
        {
            _TypeOfService = new TypeOfServiceManagerService();
            SupplierServiceManagerService = new SupplierServiceManagerService();
        }

        public ActionResult Index()
        {
            ViewBag.supplier = new SelectList(_TypeOfService.GetAllTypeOfService(), "Id", "Name");
            return View(_TypeOfService.GetAllTypeOfService());
        }

        //[HttpGet]
        //public ActionResult Edit(int id)
        //{
        //    return View(_TypeOfService.GetById(id));
        //}

        [HttpGet]
        public ActionResult Edit(int id)
        {
            return PartialView("_Edit", _TypeOfService.GetById(id));
        }

        [HttpPost]
        public ActionResult Edit(EditTypeOfServiceViewModel typeOfService)
        {
            _TypeOfService.Edit(typeOfService);

            return RedirectToAction("GetAll");
        }

        [HttpGet]
        public ActionResult Delete(int id)
        {
            SupplierServiceManagerService.DeleteListForTypeOfService(id);
            _TypeOfService.Delete(id);
            return RedirectToAction("index");
        }

        [HttpGet]
        public ActionResult Create()
        {
            return PartialView("_CreateTypeOfService");
        }

        [HttpPost]
        public ActionResult Create(CreateTypeOfServiceViewModel model)
        {
            _TypeOfService.CreateNew(model);
            return RedirectToAction("GetAll");
        }

        [HttpGet]
        public ActionResult GetAll()
        {
            ViewBag.supplier = new SelectList(_TypeOfService.GetAllTypeOfService(), "Id", "Name");
            return PartialView("_GetAll", _TypeOfService.GetAllTypeOfService());
        }
    }
}