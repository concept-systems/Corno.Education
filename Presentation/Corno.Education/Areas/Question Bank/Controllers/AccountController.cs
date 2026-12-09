using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;
using Corno.Data.Admin;
using Corno.Data.Contexts;
using Corno.Data.ViewModels;
using Corno.Education.Attributes;
using Corno.Globals;
using Corno.Globals.Constants;
using Corno.Globals.Enums;
using Corno.Logger;
using Corno.Services.Bootstrapper;
using Corno.Services.Corno.Masters.Interfaces;
using Microsoft.AspNet.Identity;
using Microsoft.AspNet.Identity.EntityFramework;
using Microsoft.Owin.Security;

namespace Corno.Education.Areas.Question_Bank.Controllers;

public class AccountController : Controller
{
    #region -- Constructors --

    public AccountController() : this(
        new UserManager<ApplicationUser>(new UserStore<ApplicationUser>(new CornoContext())))
    {
    }

    public AccountController(UserManager<ApplicationUser> userManager)
    {
        UserManager = userManager;
    }

    #endregion

    #region -- Data Members --

    private UserManager<ApplicationUser> UserManager { get; }

    private const string LoginViewPath = "~/Areas/Question Bank/Views/Account/Login.cshtml";
    private const string InstancesCacheKey = "QB_Login_Instances";
    private static readonly TimeSpan InstancesCacheDuration = TimeSpan.FromMinutes(10);

    #endregion

    #region -- Private Methods --

    private IAuthenticationManager AuthenticationManager =>
        HttpContext.GetOwinContext().Authentication;

    private async Task SignInAsync(ApplicationUser user, bool isPersistent)
    {
        AuthenticationManager.SignOut(DefaultAuthenticationTypes.ExternalCookie);
        var identity = await UserManager.CreateIdentityAsync(
            user, DefaultAuthenticationTypes.ApplicationCookie);
        AuthenticationManager.SignIn(
            new AuthenticationProperties { IsPersistent = isPersistent }, identity);
    }

    private void StoreSession(LoginViewModel viewModel, ApplicationUser user)
    {
        var instanceService = Bootstrapper.Get<IInstanceService>();
        var sessionData = new SessionData
        {
            UserId = user.Id,
            UserName = user.UserName,
            InstanceId = viewModel.InstanceId ?? 0,
            InstanceName = instanceService?.GetById(viewModel.InstanceId)?.Name ?? string.Empty,
            CollegeId = user.CollegeId ?? -1,
            UserType = user.CollegeId > 0 ? UserType.College : UserType.Admin
        };

        Session[user.UserName] = sessionData;
        Session[ModelConstants.User] = user;
        HttpContext.Session[ModelConstants.UserId] = user.Id;
        HttpContext.Session[ModelConstants.UserRole] = viewModel.SelectedRole;
        HttpContext.Session[ModelConstants.InstanceId] = sessionData.InstanceId;
        HttpContext.Session[ModelConstants.InstanceName] = sessionData.InstanceName;
    }

    private void RemoveSession(string userName)
    {
        HttpContext.Session.Remove(userName);
        HttpContext.Session.Remove(ModelConstants.UserId);
        HttpContext.Session.Remove(ModelConstants.UserRole);
        HttpContext.Session.Remove(ModelConstants.InstanceId);
        HttpContext.Session.Remove(ModelConstants.InstanceName);

        HttpContext.Session.RemoveAll();
    }

    private static List<MasterViewModel> GetCachedInstances(IInstanceService instanceService)
    {
        if (HttpRuntime.Cache[InstancesCacheKey] is List<MasterViewModel> cached)
            return cached;

        var list = instanceService.GetViewModelList(p => p.Status == StatusConstants.Active)
            .OrderByDescending(p => p.Id)
            .ToList();

        HttpRuntime.Cache.Insert(InstancesCacheKey, list, null,
            System.Web.Caching.Cache.NoAbsoluteExpiration, InstancesCacheDuration);
        return list;
    }

    #endregion

    #region -- Actions --

    [AllowAnonymous]
    public ActionResult Login(string returnUrl, string error)
    {
        var viewModel = new LoginViewModel();
        var instanceService = Bootstrapper.Get<IInstanceService>();
        if (instanceService != null)
        {
            viewModel.Instances = GetCachedInstances(instanceService);
            viewModel.InstanceId = viewModel.Instances.FirstOrDefault()?.Id ?? 0;
        }

        // Set default role to Paper Setter when role selector is disabled
        var useRoleSelector = string.Equals(
            System.Configuration.ConfigurationManager.AppSettings["UseQuestionBankRoleSelector"],
            "true",
            StringComparison.OrdinalIgnoreCase);
        viewModel.SelectedRole = useRoleSelector ? null : RoleConstants.PaperSetter;

        if (!string.IsNullOrEmpty(error))
            ModelState.AddModelError("", error);

        ViewBag.ReturnUrl = returnUrl;
        ViewBag.UseRoleSelector = useRoleSelector;
        return View(LoginViewPath, viewModel);
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [MultipleButton(Name = "action", Argument = "LogIn")]
    public async Task<ActionResult> Login(LoginViewModel viewModel, string returnUrl)
    {
        var instanceService = Bootstrapper.Get<IInstanceService>();
        try
        {
            if (string.IsNullOrEmpty(viewModel.UserName) || string.IsNullOrEmpty(viewModel.Password))
                throw new Exception("Invalid user name or password.");
            if (viewModel.InstanceId <= 0)
                throw new Exception("Please select an instance.");

            var useRoleSelector = string.Equals(
                System.Configuration.ConfigurationManager.AppSettings["UseQuestionBankRoleSelector"],
                "true",
                StringComparison.OrdinalIgnoreCase);

            // Enforce role selection when selector is enabled; default to Paper Setter when disabled
            if (useRoleSelector)
            {
                if (string.IsNullOrEmpty(viewModel.SelectedRole))
                    throw new Exception("Please select a role.");
                var allowedRoles = new[]
                {
                    RoleConstants.QuestionBank,
                    RoleConstants.PaperSettingAdmin,
                    RoleConstants.PaperSetter,
                    RoleConstants.QuestionSetter,
                    RoleConstants.QuestionChecker,
                    RoleConstants.QuestionModerator
                };
                if (!allowedRoles.Contains(viewModel.SelectedRole))
                    throw new Exception("Invalid role selected.");
            }
            else
            {
                viewModel.SelectedRole = RoleConstants.PaperSetter;
            }

            var user = await UserManager.FindAsync(viewModel.UserName, viewModel.Password)
                       ?? throw new Exception("Invalid user name or password.");

            // Validate user has the selected role
            var userRoles = await UserManager.GetRolesAsync(user.Id);
            if (!userRoles.Contains(viewModel.SelectedRole))
                throw new Exception($"You are not assigned for the selected role ({viewModel.SelectedRole}).");

            await SignInAsync(user, false);
            StoreSession(viewModel, user);

            return RedirectToAction("Index", "Home", new { area = "Question Bank" });
        }
        catch (Exception exception)
        {
            ModelState.AddModelError("", LogHandler.GetDetailException(exception).Message);
        }

        if (instanceService != null)
            viewModel.Instances = GetCachedInstances(instanceService);

        var useRoleSelectorForView = string.Equals(
            System.Configuration.ConfigurationManager.AppSettings["UseQuestionBankRoleSelector"],
            "true",
            StringComparison.OrdinalIgnoreCase);
        ViewBag.UseRoleSelector = useRoleSelectorForView;

        return View(LoginViewPath, viewModel);
    }

    public ActionResult LogOff()
    {
        RemoveSession(User.Identity.Name);
        AuthenticationManager.SignOut();
        return RedirectToAction("Login", "Account", new { area = "Question Bank" });
    }

    #endregion
}
