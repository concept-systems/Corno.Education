using Corno.Services.Corno;
using Corno.Services.Corno.Interfaces;
using Corno.Services.Login.Interfaces;
using Microsoft.AspNet.Identity.EntityFramework;

namespace Corno.Services.Login;

public class AspNetRoleService : BaseService, IAspNetRoleService
{
    private IGenericRepository<IdentityRole> _aspnetroleRepository;

    public AspNetRoleService(IUnitOfWork unitOfWork, IGenericRepository<IdentityRole> aspnetroleRepository)
    {
        UnitOfWork = unitOfWork;
        _aspnetroleRepository = aspnetroleRepository;
    }

    public IGenericRepository<IdentityRole> AspNetRoleRepository
    {
        get
        {
            if (_aspnetroleRepository != null) return _aspnetroleRepository;

            _aspnetroleRepository = new GenericRepository<IdentityRole>(UnitOfWork);
            return _aspnetroleRepository;
        }
    }
}