using System;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.ViewModels.ApplicationLog;
using System.Collections.Generic;
using HossamFullAuth.Data;
using HossamFullAuth.Services.Core;

namespace HossamFullAuth.Services.ApplicationLog
{
    public class ApplicationLogManagerService : IApplicationLogManagerService
    {
        private readonly IUnitOfWork _unitOfWork;

        public ApplicationLogManagerService()
        {
            _unitOfWork = new UnitOfWork(new AppDbContext(AppDbContext.Options));
        }

        public bool CreateNew(CreateApplicationLogViewModel newApplicationLog)
        {
            _unitOfWork.ApplicationLogRepository.Add(newApplicationLog.ApplicationLogViewModelToModel());
            _unitOfWork.CommitChanges();
            return true;
        }

        public ApplicationLogViewModel Get(int id)
        {

            if (_unitOfWork.ApplicationLogRepository.IsExist(id))
            {
                return _unitOfWork.ApplicationLogRepository.Get(id).ApplicationLogModelToViewModel();
            }

            return null;
        }

        public List<ApplicationLogViewModel> GetAllApplicationLogs()
        {
            var applicationLogs = _unitOfWork.ApplicationLogRepository.GetAllNotDeleted();
            List<ApplicationLogViewModel> applicationLogViewModel = new List<ApplicationLogViewModel>();
            foreach (var item in applicationLogs)
            {
                applicationLogViewModel.Add(item.ApplicationLogModelToViewModel());
            }

            return applicationLogViewModel;
        }

        public void Insert(Exception exception)
        {
            if (exception != null)
            {
                while (exception.InnerException != null) exception = exception.InnerException;
                var otherInfo = "Message: " + exception.Message + " StackTrace :" + exception.StackTrace +
                                   " Source: " + exception.Source;

                CreateNew(
                    new CreateApplicationLogViewModel()
                    {
                        Id = 0,
                        Data = $"Mail Service Method Send Mail",
                        Description = otherInfo,
                        Ip = "127.0.0.1",
                        Title = exception.Message ?? "",
                        Url = $"StackTrace: {exception.StackTrace}"

                    }
                );
            }
        }
    }
}
