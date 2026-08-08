using HossamFullAuth.ViewModels.User;
using System.Collections.Generic;

namespace HossamFullAuth.Services.User
{
    public interface IUserManagerService
    {
        List<ApplicationUserViewModel> GetAllUsers();
        ApplicationUserViewModel Edit(string id);
        bool CheckApplication();
        void BackUpData(string path);
    }
}
