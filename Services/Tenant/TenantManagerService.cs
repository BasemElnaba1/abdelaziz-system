using System.Collections.Generic;
using HossamFullAuth.Data;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.Services.Core;
using HossamFullAuth.ViewModels.Tenant;
using HossamFullAuth.ViewModels.TenantIdentification;
using System.IO;

namespace HossamFullAuth.Services.Tenant
{
    public class TenantManagerService : ITenantManagerService
    {
        private readonly IUnitOfWork _unitOfWork;

        public TenantManagerService(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        public TenantOperationResult CreateNew(CreateTenantViewModel newTenant, string serverPath)
        {
            var validation = ValidateIdentificationNumbers(newTenant);
            if (!validation.Succeeded)
            {
                return validation;
            }

            var currentUser = ApplicationUserService.GetUser();
            Directory.CreateDirectory(serverPath);

            //HossamFullAuth
            if (newTenant.Type == Models.Enums.Type.HossamFullAuth)
            {
                newTenant.TenantIdentifications = new HashSet<ViewTenantIdentificationViewModel>()
                {
                    new ViewTenantIdentificationViewModel()
                    {
                        AttachmentDocument = AttachmentService.CheckFileAbleToSave(newTenant.TrnNoAtt)
                            ? AttachmentService.SaveImg(newTenant.TrnNoAtt, serverPath, "Tenant")
                            : string.Empty,
                        Identification = Models.Enums.Identification.TrnNo,
                        Number = newTenant.TrnNo,
                        TenantId = newTenant.Id,
                        Type = newTenant.Type
                    },
                    new ViewTenantIdentificationViewModel()
                    {
                        AttachmentDocument = AttachmentService.CheckFileAbleToSave(newTenant.LicinseNoAtt)
                            ? AttachmentService.SaveImg(newTenant.LicinseNoAtt, serverPath, "Tenant")
                            : string.Empty,
                        Identification = Models.Enums.Identification.LicinseNo,
                        Number = newTenant.LicinseNo,
                        TenantId = newTenant.Id,
                        Type = newTenant.Type
                    },
                };
            }
            //person
            else
            {
                newTenant.TenantIdentifications = new HashSet<ViewTenantIdentificationViewModel>()
                {
                    new ViewTenantIdentificationViewModel()
                    {
                        AttachmentDocument = AttachmentService.CheckFileAbleToSave(newTenant.PassportNoAtt)
                            ? AttachmentService.SaveImg(newTenant.PassportNoAtt, serverPath, "Tenant")
                            : string.Empty,
                        Identification = Models.Enums.Identification.PassportNo,
                        Number = newTenant.PassportNo,
                        TenantId = newTenant.Id,
                        Type = newTenant.Type
                    },
                    new ViewTenantIdentificationViewModel()
                    {
                        AttachmentDocument = AttachmentService.CheckFileAbleToSave(newTenant.IdNoAtt)
                            ? AttachmentService.SaveImg(newTenant.IdNoAtt, serverPath, "Tenant")
                            : string.Empty,
                        Identification = Models.Enums.Identification.IdNo,
                        Number = newTenant.IdNo,
                        TenantId = newTenant.Id,
                        Type = newTenant.Type
                    },
                };

            }

            var tenant = newTenant.TenantViewModelToModel();
            tenant.CreatedByUser = currentUser?.Id;
            tenant.UpdatedByUser = currentUser?.Id;
            foreach (var identification in tenant.TenantIdentifications)
            {
                identification.CreatedByUser = currentUser?.Id;
                identification.UpdatedByUser = currentUser?.Id;
            }

            _unitOfWork.TenantRepository.Add(tenant);
            _unitOfWork.CommitChanges();
            return TenantOperationResult.Success();
        }

        public bool Delete(int id)
        {
            bool resutl = false;
            if (!_unitOfWork.TenantRepository.InRelations(id))
            {
                resutl = _unitOfWork.TenantRepository.Remove(id);
                _unitOfWork.CommitChanges();
            }

            return resutl;
        }

        public TenantOperationResult Edit(EditTenantViewModel tenant, string serverPath)
        {
            var currentTenant = _unitOfWork.TenantRepository.GetIncludeIdeIdentificationsAndContracts(tenant.Id);
            if (currentTenant == null || currentTenant.IsDeleted)
            {
                return TenantOperationResult.Failure(string.Empty, "This tenant no longer exists.");
            }
            var currentUser = ApplicationUserService.GetUser();
            Directory.CreateDirectory(serverPath);
            currentTenant.Email = tenant.Email;
            currentTenant.FirstName = tenant.FirstName;
            currentTenant.LastName = tenant.LastName;
            currentTenant.PhoneNo = tenant.PhoneNo;
            currentTenant.OfficeNumber = tenant.OfficeNumber;
            currentTenant.UpdatedDate = System.DateTime.Now;
            currentTenant.UpdatedByUser = currentUser?.Id;
            foreach (var item in currentTenant.TenantIdentifications)
            {
                item.UpdatedDate = System.DateTime.Now;
                item.UpdatedByUser = currentUser?.Id;
                item.TenantId = tenant.Id;
                item.Tenant = _unitOfWork.TenantRepository.Get(tenant.Id);
                switch (item.Identification)
                {
                    case Models.Enums.Identification.LicinseNo:
                        item.Number = tenant.LicinseNo;
                        item.AttachmentDocument = AttachmentService.CheckFileAbleToSave(tenant.LicinseNoAtt)
                            ? AttachmentService.SaveImg(tenant.LicinseNoAtt, serverPath, "Tenant")
                            : item.AttachmentDocument;

                        break;
                    case Models.Enums.Identification.TrnNo:
                        item.Number = tenant.TrnNo;
                        item.AttachmentDocument = AttachmentService.CheckFileAbleToSave(tenant.TrnNoAtt)
                            ? AttachmentService.SaveImg(tenant.TrnNoAtt, serverPath, "Tenant")
                            : item.AttachmentDocument;

                        break;
                    case Models.Enums.Identification.PassportNo:
                        item.AttachmentDocument = AttachmentService.CheckFileAbleToSave(tenant.PassportNoAtt)
                            ? AttachmentService.SaveImg(tenant.PassportNoAtt, serverPath, "Tenant")
                            : item.AttachmentDocument;
                        item.Number = tenant.PassportNo;

                        break;
                    case Models.Enums.Identification.IdNo:
                        item.AttachmentDocument = AttachmentService.CheckFileAbleToSave(tenant.IdNoAtt)
                            ? AttachmentService.SaveImg(tenant.IdNoAtt, serverPath, "Tenant")
                            : item.AttachmentDocument;
                        item.Number = tenant.IdNo;
                        break;
                }
            }

            _unitOfWork.TenantRepository.Edit(currentTenant);
            _unitOfWork.CommitChanges();
            return TenantOperationResult.Success();
        }

        public ViewTenantViewModel? Get(int id)
        {
            if (_unitOfWork.TenantRepository.IsExist(id))
            {
                return _unitOfWork.TenantRepository.GetIncludeIdeIdentificationsAndContracts(id)
                    .TenantModelToViewModel();
            }

            return null;
        }

        public List<ViewTenantViewModel> GetAllTenants()
        {
            var tenants = _unitOfWork.TenantRepository.GetAllNotDeletedIncludeIdeIdentificationsAndContracts();
            List<ViewTenantViewModel> tenantViewModel = new List<ViewTenantViewModel>();
            foreach (var item in tenants)
            {
                tenantViewModel.Add(item.TenantModelToViewModel());
            }

            return tenantViewModel;
        }

        public TenantIndexViewModel BuildIndexViewModel()
        {
            var tenants = GetAllTenants();
            var individuals = tenants.Count(tenant => tenant.Type == Models.Enums.Type.Person);
            return new TenantIndexViewModel(
                tenants,
                new TenantSummaryViewModel(
                    tenants.Count,
                    tenants.Count(tenant => tenant.ContractCount > 0),
                    individuals,
                    tenants.Count - individuals));
        }

        private static TenantOperationResult ValidateIdentificationNumbers(
            CreateTenantViewModel tenant)
        {
            var errors = new List<TenantOperationError>();
            switch (tenant.Type)
            {
                case Models.Enums.Type.HossamFullAuth:
                    if (string.IsNullOrWhiteSpace(tenant.TrnNo))
                    {
                        errors.Add(new TenantOperationError(nameof(tenant.TrnNo),
                            "TRN number is required for a company tenant."));
                    }

                    if (string.IsNullOrWhiteSpace(tenant.LicinseNo))
                    {
                        errors.Add(new TenantOperationError(nameof(tenant.LicinseNo),
                            "License number is required for a company tenant."));
                    }
                    break;
                case Models.Enums.Type.Person:
                    if (string.IsNullOrWhiteSpace(tenant.PassportNo))
                    {
                        errors.Add(new TenantOperationError(nameof(tenant.PassportNo),
                            "Passport number is required for an individual tenant."));
                    }

                    if (string.IsNullOrWhiteSpace(tenant.IdNo))
                    {
                        errors.Add(new TenantOperationError(nameof(tenant.IdNo),
                            "ID number is required for an individual tenant."));
                    }
                    break;
            }

            return errors.Count == 0
                ? TenantOperationResult.Success()
                : TenantOperationResult.Failure(errors);
        }
    }
}
