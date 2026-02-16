using Corno.Data.ViewModels.Admin;
using Corno.Services.Corno.Interfaces;
using Microsoft.AspNet.Identity.EntityFramework;

namespace Corno.Services.Corno.Admin.Interfaces;

public interface IRoleService : IMainService<IdentityRole>
{
    IdentityRole Create(RoleViewModel viewModel);
    IdentityRole Edit(RoleViewModel viewModel);
}