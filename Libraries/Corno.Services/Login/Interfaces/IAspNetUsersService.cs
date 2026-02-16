using Corno.Data.Admin;
using Corno.Services.Corno.Interfaces;
using Microsoft.AspNet.Identity.EntityFramework;

namespace Corno.Services.Login.Interfaces;

public interface IAspNetRoleService : IBaseService
{
    IGenericRepository<IdentityRole> AspNetRoleRepository { get; }
}