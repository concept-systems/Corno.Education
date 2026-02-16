using Corno.Data.Admin;
using Corno.Data.ViewModels.Admin;
using Corno.Services.Corno.Interfaces;
using System.Collections.Generic;

namespace Corno.Services.Corno.Admin.Interfaces;

public interface IUserService : IMainService<ApplicationUser>
{
    UserCrudViewModel GetViewModelWithRoles(string id);

    ApplicationUser Create(UserCrudViewModel viewModel);
    ApplicationUser CreateUser(string mobileNo, List<string> roles);
    ApplicationUser Edit(UserCrudViewModel viewModel);

    ApplicationUser ChangePassword(UserCrudViewModel viewModel);
}