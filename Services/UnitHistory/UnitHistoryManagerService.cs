using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.ViewModels.UnitHistory;
using System.Collections.Generic;
using HossamFullAuth.Data;
using HossamFullAuth.Services.Core;

namespace HossamFullAuth.Services.UnitHistory
{
    public class UnitHistoryManagerService : IUnitHistoryManagerService
    {
        private  readonly IUnitOfWork _unitOfWork;
        public UnitHistoryManagerService()
        {
            _unitOfWork = new UnitOfWork(new AppDbContext(AppDbContext.Options));
        }
        
        public bool CreateNew(CreateUnitHistoryViewModel newUnitHistory)
        {
            _unitOfWork.UnitHistoryRepository.Add(newUnitHistory.UnitHistoryViewModelToModel());
            _unitOfWork.CommitChanges();
            return true;
        }
        public List<ViewUnitHistoryViewModel> GetAllUnitHistorys()
        {
             var unitHistorys = _unitOfWork.UnitHistoryRepository.GetRecentUnitHistorys();
            List<ViewUnitHistoryViewModel> unitHistoryViewModel = new List<ViewUnitHistoryViewModel>();
            foreach (var item in unitHistorys)
            {
                unitHistoryViewModel.Add(item.UnitHistoryModelToViewModel());
            }
            return unitHistoryViewModel;
        }
    }
}