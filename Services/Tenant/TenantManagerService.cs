using System.Collections.Generic;
using HossamFullAuth.Data;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.FileStorage;
using HossamFullAuth.ViewModels.Tenant;
using HossamFullAuth.ViewModels.TenantIdentification;
using Microsoft.AspNetCore.Http;

namespace HossamFullAuth.Services.Tenant
{
    public class TenantManagerService : ITenantManagerService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IFileStorageService _fileStorageService;
        private readonly ICurrentUser _currentUser;

        public TenantManagerService(
            IUnitOfWork unitOfWork,
            IFileStorageService fileStorageService,
            ICurrentUser currentUser)
        {
            _unitOfWork = unitOfWork;
            _fileStorageService = fileStorageService;
            _currentUser = currentUser;
        }

        public TenantOperationResult CreateNew(CreateTenantViewModel newTenant)
        {
            var userId = _currentUser.UserId ?? string.Empty;
            TrimTenantFields(newTenant);
            var validation = ValidateIdentificationNumbers(newTenant);
            if (!validation.Succeeded)
            {
                return validation;
            }

            var uniqueness = ValidateUniqueness(newTenant, excludeTenantId: null);
            if (!uniqueness.Succeeded)
            {
                return uniqueness;
            }

            var savedFiles = new List<string>();
            try
            {

            //HossamFullAuth
            if (newTenant.Type == Models.Enums.Type.HossamFullAuth)
            {
                newTenant.TenantIdentifications = new HashSet<ViewTenantIdentificationViewModel>()
                {
                    new ViewTenantIdentificationViewModel()
                    {
                        AttachmentDocument = SaveOptional(newTenant.TrnNoAtt, string.Empty, savedFiles),
                        Identification = Models.Enums.Identification.TrnNo,
                        Number = newTenant.TrnNo,
                        TenantId = newTenant.Id,
                        Type = newTenant.Type
                    },
                    new ViewTenantIdentificationViewModel()
                    {
                        AttachmentDocument = SaveOptional(newTenant.LicinseNoAtt, string.Empty, savedFiles),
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
                        AttachmentDocument = SaveOptional(newTenant.PassportNoAtt, string.Empty, savedFiles),
                        Identification = Models.Enums.Identification.PassportNo,
                        Number = newTenant.PassportNo,
                        TenantId = newTenant.Id,
                        Type = newTenant.Type
                    },
                    new ViewTenantIdentificationViewModel()
                    {
                        AttachmentDocument = SaveOptional(newTenant.IdNoAtt, string.Empty, savedFiles),
                        Identification = Models.Enums.Identification.IdNo,
                        Number = newTenant.IdNo,
                        TenantId = newTenant.Id,
                        Type = newTenant.Type
                    },
                };

            }

            var tenant = newTenant.TenantViewModelToModel();
            tenant.CreatedByUser = userId;
            tenant.UpdatedByUser = userId;
            foreach (var identification in tenant.TenantIdentifications)
            {
                identification.CreatedByUser = userId;
                identification.UpdatedByUser = userId;
            }

            _unitOfWork.TenantRepository.Add(tenant);
            _unitOfWork.CommitChanges();
            return TenantOperationResult.Success(tenant.Id);
            }
            catch (FileValidationException exception)
            {
                Cleanup(savedFiles);
                return TenantOperationResult.Failure(string.Empty, exception.Message);
            }
            catch
            {
                Cleanup(savedFiles);
                throw;
            }
        }

        public bool Delete(int id)
        {
            bool resutl = false;
            if (!_unitOfWork.TenantRepository.InRelations(id))
            {
                resutl = _unitOfWork.TenantRepository.SoftDelete(id);
                _unitOfWork.CommitChanges();
            }

            return resutl;
        }

        public TenantOperationResult Edit(EditTenantViewModel tenant)
        {
            var userId = _currentUser.UserId ?? string.Empty;
            var currentTenant = _unitOfWork.TenantRepository.GetIncludeIdeIdentificationsAndContracts(tenant.Id);
            if (currentTenant == null || currentTenant.IsDeleted)
            {
                return TenantOperationResult.Failure(string.Empty, "This tenant no longer exists.");
            }

            TrimTenantFields(tenant);
            var uniqueness = ValidateUniqueness(tenant, excludeTenantId: tenant.Id);
            if (!uniqueness.Succeeded)
            {
                return uniqueness;
            }

            var savedFiles = new List<string>();
            try
            {
            currentTenant.Email = tenant.Email;
            currentTenant.FirstName = tenant.FirstName;
            currentTenant.LastName = tenant.LastName;
            currentTenant.PhoneNo = tenant.PhoneNo;
            currentTenant.OfficeNumber = tenant.OfficeNumber;
            currentTenant.UpdatedDate = System.DateTime.Now;
            currentTenant.UpdatedByUser = userId;
            foreach (var item in currentTenant.TenantIdentifications)
            {
                item.UpdatedDate = System.DateTime.Now;
                item.UpdatedByUser = userId;
                item.TenantId = tenant.Id;
                item.Tenant = _unitOfWork.TenantRepository.Get(tenant.Id);
                switch (item.Identification)
                {
                    case Models.Enums.Identification.LicinseNo:
                        item.Number = tenant.LicinseNo;
                        item.AttachmentDocument = SaveOptional(tenant.LicinseNoAtt, item.AttachmentDocument, savedFiles);

                        break;
                    case Models.Enums.Identification.TrnNo:
                        item.Number = tenant.TrnNo;
                        item.AttachmentDocument = SaveOptional(tenant.TrnNoAtt, item.AttachmentDocument, savedFiles);

                        break;
                    case Models.Enums.Identification.PassportNo:
                        item.AttachmentDocument = SaveOptional(tenant.PassportNoAtt, item.AttachmentDocument, savedFiles);
                        item.Number = tenant.PassportNo;

                        break;
                    case Models.Enums.Identification.IdNo:
                        item.AttachmentDocument = SaveOptional(tenant.IdNoAtt, item.AttachmentDocument, savedFiles);
                        item.Number = tenant.IdNo;
                        break;
                }
            }

            _unitOfWork.TenantRepository.Edit(currentTenant);
            _unitOfWork.CommitChanges();
            return TenantOperationResult.Success();
            }
            catch (FileValidationException exception)
            {
                Cleanup(savedFiles);
                return TenantOperationResult.Failure(string.Empty, exception.Message);
            }
            catch
            {
                Cleanup(savedFiles);
                throw;
            }
        }

        private string SaveOptional(
            IFormFile? file,
            string? existingStorageKey,
            ICollection<string> savedFiles)
        {
            if (file == null)
            {
                return existingStorageKey ?? string.Empty;
            }

            var storageKey = _fileStorageService.Save(file, "tenants");
            savedFiles.Add(storageKey);
            return storageKey;
        }

        private void Cleanup(IEnumerable<string> storageKeys)
        {
            foreach (var storageKey in storageKeys)
            {
                _fileStorageService.Delete(storageKey);
            }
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

        private static void TrimTenantFields(ViewTenantViewModel tenant)
        {
            tenant.Email = tenant.Email?.Trim() ?? string.Empty;
            tenant.TrnNo = tenant.TrnNo?.Trim() ?? string.Empty;
            tenant.LicinseNo = tenant.LicinseNo?.Trim() ?? string.Empty;
            tenant.PassportNo = tenant.PassportNo?.Trim() ?? string.Empty;
            tenant.IdNo = tenant.IdNo?.Trim() ?? string.Empty;
        }

        private TenantOperationResult ValidateUniqueness(
            ViewTenantViewModel tenant,
            int? excludeTenantId)
        {
            var errors = new List<TenantOperationError>();
            var existingTenants = _unitOfWork.TenantRepository
                .GetAllNotDeletedIncludeIdeIdentifications()
                .Where(other => !excludeTenantId.HasValue || other.Id != excludeTenantId.Value)
                .ToList();

            if (!string.IsNullOrWhiteSpace(tenant.Email)
                && existingTenants.Any(other =>
                    string.Equals(other.Email?.Trim(), tenant.Email, StringComparison.OrdinalIgnoreCase)))
            {
                errors.Add(new TenantOperationError(nameof(tenant.Email),
                    "A tenant with this email address already exists."));
            }

            var existingIds = existingTenants
                .SelectMany(other => other.TenantIdentifications)
                .ToList();

            if (tenant.Type == Models.Enums.Type.HossamFullAuth)
            {
                if (!string.IsNullOrWhiteSpace(tenant.TrnNo)
                    && existingIds.Any(id =>
                        id.Identification == Models.Enums.Identification.TrnNo
                        && string.Equals(id.Number?.Trim(), tenant.TrnNo, StringComparison.OrdinalIgnoreCase)))
                {
                    errors.Add(new TenantOperationError(nameof(tenant.TrnNo),
                        "A tenant with this TRN number already exists."));
                }

                if (!string.IsNullOrWhiteSpace(tenant.LicinseNo)
                    && existingIds.Any(id =>
                        id.Identification == Models.Enums.Identification.LicinseNo
                        && string.Equals(id.Number?.Trim(), tenant.LicinseNo, StringComparison.OrdinalIgnoreCase)))
                {
                    errors.Add(new TenantOperationError(nameof(tenant.LicinseNo),
                        "A tenant with this license number already exists."));
                }
            }
            else if (tenant.Type == Models.Enums.Type.Person)
            {
                if (!string.IsNullOrWhiteSpace(tenant.PassportNo)
                    && existingIds.Any(id =>
                        id.Identification == Models.Enums.Identification.PassportNo
                        && string.Equals(id.Number?.Trim(), tenant.PassportNo, StringComparison.OrdinalIgnoreCase)))
                {
                    errors.Add(new TenantOperationError(nameof(tenant.PassportNo),
                        "A tenant with this passport number already exists."));
                }

                if (!string.IsNullOrWhiteSpace(tenant.IdNo)
                    && existingIds.Any(id =>
                        id.Identification == Models.Enums.Identification.IdNo
                        && string.Equals(id.Number?.Trim(), tenant.IdNo, StringComparison.OrdinalIgnoreCase)))
                {
                    errors.Add(new TenantOperationError(nameof(tenant.IdNo),
                        "A tenant with this ID number already exists."));
                }
            }

            return errors.Count == 0
                ? TenantOperationResult.Success()
                : TenantOperationResult.Failure(errors);
        }
    }
}
