using System;
using HossamFullAuth.ViewModels.ApplicationLog;
using System.Collections.Generic;

namespace HossamFullAuth.Services.ApplicationLog
{
    public interface IApplicationLogManagerService
    {
        bool CreateNew(CreateApplicationLogViewModel applicationLog);
        List<ApplicationLogViewModel> GetAllApplicationLogs();
        ApplicationLogViewModel Get(int id);
        void Insert(Exception exception);
    }
}
