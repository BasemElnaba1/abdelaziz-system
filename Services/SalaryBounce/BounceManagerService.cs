using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.Repositories.SalaryBounce.Interface;
using HossamFullAuth.Repositories.SalaryBounce.Repository;
using HossamFullAuth.ViewModels.SalaryBounce;

namespace HossamFullAuth.Services.SalaryBounce
{
    public class BounceManagerService : IBounceManagerService
    {
        private readonly IUnitOfWork _unitOfWork;

        public BounceManagerService(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        public void ClearBounces(int empId , DateTime date)
        {
            _unitOfWork.BounceRepository.ClearBounce(empId, date);
            _unitOfWork.CommitChanges();
        }

        public bool CreateNew(ViewBounceViewModel bounce)
        {
            var olddate = DateTime.Now.AddMonths(1);
            DateTime newDate = new DateTime(olddate.Year, olddate.Month, 25,
                0, 0, 0, olddate.Kind);

            var newBounce = new HossamFullAuth.Models.Entities.Bounce
            {
                EmployeeId = bounce.EmployeeId,
                Ammount = bounce.Ammount,
                State = "pending",
                //date//////////////////////////////////////////
                Date = newDate
            };
            _unitOfWork.BounceRepository.Add(newBounce);
            _unitOfWork.CommitChanges();
            return true;
        }

        public void Delete(int id)
        {
            _unitOfWork.BounceRepository.SoftDelete(id);
            _unitOfWork.CommitChanges();
        }

        public void Edit(ViewBounceViewModel model)
        {
            var selectedBounce = _unitOfWork.BounceRepository.Get(model.Id);
            selectedBounce.Ammount = model.Ammount;
            //selectedBounce.Date = model.Date;
            _unitOfWork.CommitChanges();
        }

        public List<ViewBounceViewModel> GetAllForEmplyoee(int id)
        {
            var dbBounce = _unitOfWork.BounceRepository.GetAllForEmplyoee(id);

            List<ViewBounceViewModel> vmList = new List<ViewBounceViewModel>();

            foreach (var item in dbBounce)
            {
                vmList.Add(new ViewBounceViewModel
                {
                     Ammount = item.Ammount,
                     Date = item.Date, 
                     EmployeeId = item.EmployeeId,
                     Id =item.Id,
                     State =item.State
                });
            }

            return vmList;
        }

        public ViewBounceViewModel GetById(int id)
        {
            var bounce = _unitOfWork.BounceRepository.Get(id);
            return new ViewBounceViewModel
            {
                Id = bounce.Id,
                Ammount = bounce.Ammount,
                Date = bounce.Date
            };
        }
    }
}
