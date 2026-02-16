using Corno.Services.Corno.Interfaces;
using Microsoft.AspNet.Identity.EntityFramework;
using System.Collections.Generic;

namespace Corno.Services.Corno.Admin.Interfaces;

public interface IUserRoleService : IMainService<IdentityUserRole>
{
    void AddRoles(string userId, List<string> roleNames);
}