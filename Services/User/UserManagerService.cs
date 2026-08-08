using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.IO;
using System.Linq;
using HossamFullAuth.Data;
using HossamFullAuth.Models;
using HossamFullAuth.ViewModels.User;
using Microsoft.AspNet.Identity;
using Microsoft.AspNet.Identity.EntityFramework;
using Microsoft.SqlServer.Management.Common;
using Microsoft.SqlServer.Management.Smo;

namespace HossamFullAuth.Services.User
{
    public class UserManagerService : IUserManagerService
    {
        public ApplicationUserViewModel Edit(string id)
        {
            ApplicationUserViewModel userViewModel;
            using (var db = new AppDbContext(AppDbContext.Options))
            {


                using (new RoleManager<IdentityRole>(new RoleStore<IdentityRole>(db)))
                {
                    using (var userStore = new UserStore<ApplicationUser>(db))
                    {
                        var userManager = new UserManager<ApplicationUser>(userStore);
                        var user = userManager.FindById(id);
                        switch (user.IsLocked)
                        {
                            case true:
                                user.IsLocked = false;
                                user.UnLockeDate = DateTime.Now;
                                userManager.AddToRole(id, "user");
                                break;
                            case false:
                                user.IsLocked = true;
                                user.LockeDate = DateTime.Now;
                                userManager.RemoveFromRole(id, "user");
                                break;
                        }

                        userViewModel = new ApplicationUserViewModel()
                        {
                            IsLocked = user.IsLocked,
                            Id = user.Id,
                            UserName = user.UserName,
                            Mail = user.Email
                        };

                    }
                }

            }

            return userViewModel;
        }

        public bool CheckApplication()
        {
            using (var db = new AppDbContext(AppDbContext.Options))
            {

                var expireDate = db.Configurations.FirstOrDefault();
                if (expireDate != null && expireDate.IsValid)
                {
                    if (expireDate.LockDate > DateTime.Parse(DateTime.Now.ToShortDateString()))
                    {
                        return true;
                    }

                    return false;
                }

                return true;
            }
        }

        public void BackUpData(string path)
        {
            Server dbServer = new Server(new ServerConnection(Core.ApplicationService.ReadFromWebConfig("server"),
                Core.ApplicationService.ReadFromWebConfig("serverusername"),
                Core.ApplicationService.ReadFromWebConfig("serverpassword")));
            Backup dbbackup = new Backup()
            {
                Action = BackupActionType.Database, Database = "DB_A54A39_AbdulAlaziz",
            };
            string filePath =
                $"DB_A54A39_AbdulAlaziz-{DateTime.Now.Year}-{DateTime.Now.Month}-{DateTime.Now.Day}-{DateTime.Now.Hour}-{DateTime.Now.Minute}-{DateTime.Now.Second}.bak";
            dbbackup.Devices.AddDevice(filePath, DeviceType.File);
            dbbackup.Initialize = true;
            dbbackup.SqlBackup(dbServer);
            //File.Move(Core.ApplicationService.ReadFromWebConfig("serverpath") + filePath,
            //    path + "\\" + filePath);

        }

        public List<ApplicationUserViewModel> GetAllUsers()
        {
            // ReSharper disable once RedundantAssignment
            var listOfRole = new List<IdentityRole>();
            // ReSharper disable once RedundantAssignment
            var listOfUser = new List<ApplicationUser>();
            using (var db = new AppDbContext(AppDbContext.Options))
            {

                using (new RoleManager<IdentityRole>(new RoleStore<IdentityRole>(db)))
                {
                    using (var userStore = new UserStore<ApplicationUser>(db))
                    {
                        var userManager = new UserManager<ApplicationUser>(userStore);
                        listOfUser = userManager.Users.Include(r => r.Roles).ToList();
                        listOfRole = db.Roles.ToList();
                        var list = new List<ApplicationUserViewModel>();
                        foreach (var user in listOfUser)
                        {
                            if (user.Roles.Any(r =>
                                    r.RoleId == listOfRole.FirstOrDefault(ry => ry.Name == "user")?.Id)
                                || user.IsLocked)
                            {

                                list.Add(new ApplicationUserViewModel()
                                {
                                    Id = user.Id,
                                    Mail = user.Email,
                                    UserName = user.UserName,
                                    IsLocked = user.IsLocked
                                });
                            }
                        }

                        return list;
                    }

                }
            }
        }
    }
}
