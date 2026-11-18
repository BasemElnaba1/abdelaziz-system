using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.ViewModels.TaxPayment;
using System;
using System.Collections.Generic;
using System.Linq;
using HossamFullAuth.Data;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Core;
using HossamFullAuth.ViewModels.TaxSetting;

namespace HossamFullAuth.Services.TaxPayment
{
    public class TaxPaymentManagerService : ITaxPaymentManagerService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUser _currentUser;

        public TaxPaymentManagerService(IUnitOfWork unitOfWork, ICurrentUser currentUser)
        {
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public bool CreateNew(CreateTaxPaymentViewModel newTaxPayment)
        {
            _unitOfWork.TaxesPaymentsRepository.Add(newTaxPayment.TaxPaymentViewModelToModel());
            _unitOfWork.CommitChanges();
            return true;
        }

        public bool Delete(int id)
        {

            _unitOfWork.TaxesPaymentsRepository.SoftDelete(id);
            return _unitOfWork.CommitChanges() > 0;
        }

        public void Edit(EditTaxPaymentViewModel taxPayment)
        {
            var currentTaxPayment = _unitOfWork.TaxesPaymentsRepository.Get(taxPayment.Id);
            currentTaxPayment.Amount = taxPayment.Amount;
            currentTaxPayment.OwnerId = taxPayment.OwnerId;
            currentTaxPayment.IsPay = taxPayment.IsPay;
            currentTaxPayment.IsPayDate = taxPayment.IsPayDate;
            currentTaxPayment.PaymentFormDate = taxPayment.PaymentFormDate;
            currentTaxPayment.PaymentToDate = taxPayment.PaymentToDate;
            currentTaxPayment.UpdatedDate = DateTime.Now;
            _unitOfWork.TaxesPaymentsRepository.Edit(currentTaxPayment);
            _unitOfWork.CommitChanges();
        }

        public ViewTaxPaymentViewModel? Get(int id)
        {
            return _unitOfWork.TaxesPaymentsRepository.Get(id)?.TaxPaymentModelToViewModel();
        }

        public ViewTaxPaymentViewModel? GetPayable(int id)
        {
            var tax = Get(id);
            return tax is { IsPay: false } ? tax : null;
        }

        public List<ViewTaxPaymentViewModel> GetAllTaxPayments()
        {
            var taxPayments = _unitOfWork.TaxesPaymentsRepository.GetAllNotDeletedIncludeOwners();
            List<ViewTaxPaymentViewModel> taxPaymentViewModel = new List<ViewTaxPaymentViewModel>();
            foreach (var item in taxPayments)
            {
                var temp = item.TaxPaymentModelToViewModel();
                temp.Owner = item.Owner.OwnerModelToViewModel();
                taxPaymentViewModel.Add(temp);
            }

            return taxPaymentViewModel;
        }

        public void Generate(ICollection<Models.Entities.Payment> resultContractPayments, int ownerId,
            DateTime startDate, DateTime endDate)
        {
            var taxSetting = _unitOfWork.TaxSettingsRepository.GetAllNotDeletedByOwnerId(ownerId).OrderBy(l => l.From)
                .Select(l => l.TaxModelToViewModel()).ToList();
            if (taxSetting.Count == 0)
            {
                taxSetting = new List<ViewTaxSettingViewModel>();
                for (int i = startDate.Year - 1; i < endDate.Year + 1; i++)
                {
                    taxSetting.Add(
                        new ViewTaxSettingViewModel()
                            {Id = 0, From = new DateTime(i, 11, 1), To = new DateTime(i + 1, 01, 31)});
                    taxSetting.Add(new ViewTaxSettingViewModel()
                        {Id = 0, From = new DateTime(i + 1, 02, 1), To = new DateTime(i + 1, 04, 30)});
                    taxSetting.Add(new ViewTaxSettingViewModel()
                        {Id = 0, From = new DateTime(i + 1, 05, 1), To = new DateTime(i + 1, 07, 31)});
                    taxSetting.Add(new ViewTaxSettingViewModel()
                        {Id = 0, From = new DateTime(i + 1, 08, 1), To = new DateTime(i + 1, 10, 31)});

                }
            }
            else
            {
                List<ViewTaxSettingViewModel> taxs = new List<ViewTaxSettingViewModel>();
                foreach (var tax in taxSetting)
                {
                    if (tax.From.Month < tax.To.Month)
                    {

                        tax.Id = 0;
                        tax.From = new DateTime(startDate.Year, tax.From.Month, tax.From.Day);
                        tax.To = new DateTime(startDate.Year, tax.To.Month, tax.To.Day);
                    }
                    else
                    {
                        tax.Id = 0;
                        tax.From = new DateTime(startDate.Year - 1, tax.From.Month, tax.From.Day);
                        tax.To = new DateTime(startDate.Year, tax.To.Month, tax.To.Day);
                    }
                }

                for (int i = startDate.Year; i < endDate.Year + 1; i++)
                {
                    foreach (var tax in taxSetting)
                    {
                        if (tax.From.Month < tax.To.Month)
                        {

                            taxs.Add(new ViewTaxSettingViewModel()
                            {
                                Id = 0,
                                To = new DateTime(i, tax.To.Month, tax.To.Day),
                                From = new DateTime(i, tax.From.Month, tax.From.Day)
                            });
                        }
                        else
                        {

                            taxs.Add(new ViewTaxSettingViewModel()
                            {
                                Id = 0,
                                To = new DateTime(i, tax.To.Month, tax.To.Day),
                                From = new DateTime(i - 1, tax.From.Month, tax.From.Day)
                            });
                        }
                    }
                }

                taxSetting.AddRange(taxs);
                taxSetting = taxSetting.OrderBy(l => l.From).ToList();
                taxSetting = taxSetting.Distinct(new ViewTaxSettingViewModelCompare()).ToList();
            }

            var payments = resultContractPayments.Where(l => l.Type == PaymentType.VatPayment).ToList();
            foreach (var p in payments)
            {
                for (int i = 0; i < taxSetting.Count; i++)
                {
                    if (p.Date >= taxSetting[i].From && p.Date <= taxSetting[i].To)
                    {
                        Models.Entities.TaxPayment tempTaxPayment =
                            _unitOfWork.TaxesPaymentsRepository.GetByDate(taxSetting[i].To, taxSetting[i].From,
                                ownerId);


                        if (tempTaxPayment == null)
                        {
                            CreateNew(new CreateTaxPaymentViewModel()
                            {
                                Id = 0,
                                Amount = p.Amount,
                                OwnerId = ownerId,
                                PaymentFormDate = taxSetting[i].From,
                                PaymentToDate = taxSetting[i].To

                            });
                            _unitOfWork.CommitChanges();
                        }

                        else
                        {
                            if (!tempTaxPayment.IsPay)
                            {
                                tempTaxPayment.Amount = tempTaxPayment.Amount + p.Amount;
                                tempTaxPayment.UpdatedByUser = _currentUser.UserId ?? string.Empty;
                                tempTaxPayment.UpdatedDate = DateTime.Now;
                                _unitOfWork.CommitChanges();
                            }
                            else
                            {

                                CreateNew(new CreateTaxPaymentViewModel()
                                {
                                    Id = 0,
                                    Amount = p.Amount,
                                    OwnerId = ownerId,
                                    PaymentFormDate = taxSetting[i].From,
                                    PaymentToDate = taxSetting[i].To
                                });



                                _unitOfWork.CommitChanges();
                            }
                        }
                    }
                }



            }


        }

        public IEnumerable<ViewTaxPaymentViewModel> GetAllTaxPaymentsNotPay()
        {
            var list = _unitOfWork.TaxesPaymentsRepository.GetAllIncludeOwnersNotPay();
            var taxesList = new List<ViewTaxPaymentViewModel>();
            foreach (var tax in list)
            {
                var temp = tax.TaxPaymentModelToViewModel();
                temp.Owner = tax.Owner.OwnerModelToViewModel();
                taxesList.Add(temp);
            }

            return taxesList;
        }

        public void PayTax(int id)
        {
            var result = _unitOfWork.TaxesPaymentsRepository.Get(id);
            if (result != null)
            {
                result.IsPay = true;
                result.IsPayDate = DateTime.Now;
                result.UpdatedByUser = _currentUser.UserId ?? string.Empty;
                _unitOfWork.CommitChanges();

            }
        }

        public IEnumerable<ViewTaxPaymentViewModel> GetAllTaxPaymentsByOwner(int id)
        {
            return _unitOfWork.TaxesPaymentsRepository.GetAllTaxPaymentsByOwner(id)
                .Select(l => l.TaxPaymentModelToViewModel());
        }

        public bool AddAttachment(EditTaxPaymentViewModel viewModel, string path)
        {
            var currentTaxPayment = _unitOfWork.TaxesPaymentsRepository.Get(viewModel.Id);
            if (currentTaxPayment == null) return false;
            currentTaxPayment.UpdatedDate = DateTime.Now;
            currentTaxPayment.TaxAttachment = AttachmentService.CheckFileAbleToSave(viewModel.TaxAttachment)
                ? AttachmentService.SaveImg(viewModel.TaxAttachment, path,
                    "Taxes")
                : currentTaxPayment.TaxAttachment;
            _unitOfWork.TaxesPaymentsRepository.Edit(currentTaxPayment);
            _unitOfWork.CommitChanges();
            return true;
        }

        public bool Pay(EditTaxPaymentViewModel model, string mapPath)
        {
            var currentTaxPayment = _unitOfWork.TaxesPaymentsRepository.Get(model.Id);
            if (currentTaxPayment == null || currentTaxPayment.IsPay) return false;
            currentTaxPayment.UpdatedDate = DateTime.Now;
            currentTaxPayment.IsPay = true;
            currentTaxPayment.IsPayDate = model.IsPayDate;
            currentTaxPayment.TaxAttachment = AttachmentService.CheckFileAbleToSave(model.TaxAttachment)
                ? AttachmentService.SaveImg(model.TaxAttachment, mapPath,
                    "Taxes")
                : currentTaxPayment.TaxAttachment;
            _unitOfWork.TaxesPaymentsRepository.Edit(currentTaxPayment);
            _unitOfWork.CommitChanges();
            return true;
        }

        public bool EditDate(EditTaxPaymentViewModel model)
        {
            var currentTaxPayment = _unitOfWork.TaxesPaymentsRepository.Get(model.Id);
            if (currentTaxPayment == null) return false;
            currentTaxPayment.IsPayDate = model.IsPayDate;
            _unitOfWork.TaxesPaymentsRepository.Edit(currentTaxPayment);
            _unitOfWork.CommitChanges();
            return true;
        }
    }
}
