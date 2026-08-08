using System.Collections.Generic;
using HossamFullAuth.Data;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.Services.Core;
using HossamFullAuth.ViewModels.Tenant;
using HossamFullAuth.ViewModels.TenantIdentification;

namespace HossamFullAuth.Services.Tenant
{
    public class TenantManagerService : ITenantManagerService
    {
        private readonly IUnitOfWork _unitOfWork;

        public TenantManagerService()
        {
            _unitOfWork = new UnitOfWork(new AppDbContext(AppDbContext.Options));
        }

        public bool CreateNew(CreateTenantViewModel newTenant, string serverPath)
        {

            //HossamFullAuth
            if (newTenant.Type == Models.Enums.Type.HossamFullAuth)
            {
                newTenant.TenantIdentifications = new HashSet<ViewTenantIdentificationViewModel>()
                {
                    new ViewTenantIdentificationViewModel()
                    {
                        AttachmentDocument = AttachmentService.CheckFileAbleToSave(newTenant.TrnNoAtt)
                            ? AttachmentService.SaveImg(newTenant.TrnNoAtt, serverPath, "Tenant")
                            : null,
                        Identification = Models.Enums.Identification.TrnNo,
                        Number = newTenant.TrnNo,
                        TenantId = newTenant.Id,
                        Type = newTenant.Type
                    },
                    new ViewTenantIdentificationViewModel()
                    {
                        AttachmentDocument = AttachmentService.CheckFileAbleToSave(newTenant.LicinseNoAtt)
                            ? AttachmentService.SaveImg(newTenant.LicinseNoAtt, serverPath, "Tenant")
                            : null,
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
                            : null,
                        Identification = Models.Enums.Identification.PassportNo,
                        Number = newTenant.PassportNo,
                        TenantId = newTenant.Id,
                        Type = newTenant.Type
                    },
                    new ViewTenantIdentificationViewModel()
                    {
                        AttachmentDocument = AttachmentService.CheckFileAbleToSave(newTenant.IdNoAtt)
                            ? AttachmentService.SaveImg(newTenant.IdNoAtt, serverPath, "Tenant")
                            : null,
                        Identification = Models.Enums.Identification.IdNo,
                        Number = newTenant.IdNo,
                        TenantId = newTenant.Id,
                        Type = newTenant.Type
                    },
                };

            }

            _unitOfWork.TenantRepository.Add(newTenant.TenantViewModelToModel());
            _unitOfWork.CommitChanges();
            return true;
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

        public void Edit(EditTenantViewModel tenant, string serverPath)
        {
            var currentTenant = _unitOfWork.TenantRepository.Get(tenant.Id);
            currentTenant.Email = tenant.Email;
            currentTenant.FirstName = tenant.FirstName;
            currentTenant.LastName = tenant.LastName;
            currentTenant.PhoneNo = tenant.PhoneNo;
            currentTenant.OfficeNumber = tenant.OfficeNumber;
            currentTenant.UpdatedDate = System.DateTime.Now;
            foreach (var item in currentTenant.TenantIdentifications)
            {
                item.UpdatedDate = System.DateTime.Now;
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
        }

        public ViewTenantViewModel Get(int id)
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
    }
}
