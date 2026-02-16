using Microsoft.AspNet.Identity;
using Microsoft.AspNet.Identity.EntityFramework;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Corno.Data.Contexts;

namespace Corno.Data.Admin;

public class ApplicationUser : IdentityUser
{
    [Required]
    public string FirstName { get; set; }

    [Required]
    public string LastName { get; set; }

    public int? CollegeId { get; set; }
    public int? CourseId { get; set; }
    public string Type { get; set; }

    /// <summary>Not stored; used for temporary password display (e.g. after CreateUser).</summary>
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string Password { get; set; }
}

public class IdentityManager
{
    public bool RoleExists(string name)
    {
        var roleManager = new RoleManager<IdentityRole>(
            new RoleStore<IdentityRole>(new CornoContext()));
        return roleManager.RoleExists(name);
    }


    public bool CreateRole(string name)
    {
        var roleManager = new RoleManager<IdentityRole>(
            new RoleStore<IdentityRole>(new CornoContext()));
        var idResult = roleManager.Create(new IdentityRole(name));
        return idResult.Succeeded;
    }

    public bool EditRole(IdentityRole role)
    {
        var roleManager = new RoleManager<IdentityRole>(
            new RoleStore<IdentityRole>(new CornoContext()));
        IdentityRole roleToUpdate = roleManager.FindById(role.Id);
        if (roleToUpdate != null) roleToUpdate.Name = role.Name;
        var idResult = roleManager.Update(roleToUpdate);
        return idResult.Succeeded;
    }

    public bool EditRole(AspNetRole role)
    {
        return EditRole(new IdentityRole { Id = role.Id, Name = role.Name });
    }

    public bool DeleteRole(IdentityRole role)
    {
        var roleManager = new RoleManager<IdentityRole>(
            new RoleStore<IdentityRole>(new CornoContext()));
        IdentityRole roleToDelete = roleManager.FindById(role.Id);
        var idResult = roleManager.Delete(roleToDelete);
        return idResult.Succeeded;
    }

    public bool DeleteRole(AspNetRole role)
    {
        return DeleteRole(new IdentityRole { Id = role.Id, Name = role.Name });
    }


    public bool CreateUser(ApplicationUser user, string password)
    {
        var userManager = new UserManager<ApplicationUser>(
            new UserStore<ApplicationUser>(new CornoContext()));
        var idResult = userManager.Create(user, password);
        return idResult.Succeeded;
    }


    public bool AddUserToRole(string userId, string roleName)
    {
        var userManager = new UserManager<ApplicationUser>(
            new UserStore<ApplicationUser>(new CornoContext()));
        var idResult = userManager.AddToRole(userId, roleName);
        return idResult.Succeeded;
    }


    public void ClearUserRoles(string userId)
    {
        var userManager = new UserManager<ApplicationUser>(
            new UserStore<ApplicationUser>(new CornoContext()));
        var roleManager = new RoleManager<IdentityRole>(
            new RoleStore<IdentityRole>(new CornoContext()));
        var user = userManager.FindById(userId);
        var currentRoles = new List<IdentityUserRole>();
        currentRoles.AddRange(user.Roles);
        foreach (var role in currentRoles)
        {
            userManager.RemoveFromRole(userId, roleManager.FindById(role.RoleId).Name);
        }
    }
}