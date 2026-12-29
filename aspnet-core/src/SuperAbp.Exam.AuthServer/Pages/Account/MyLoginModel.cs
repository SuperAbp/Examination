using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using System.Threading.Tasks;
using Volo.Abp.Account.Web;
using Volo.Abp.Account.Web.Pages.Account;
using Volo.Abp.AspNetCore.Mvc.MultiTenancy;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Identity;

namespace SuperAbp.Exam.Pages.Account
{
    [Dependency(ReplaceServices = true)]
    [ExposeServices(typeof(LoginModel))]
    public class MyLoginModel : LoginModel
    {
        private readonly IAbpTenantAppService _tenantAppService;
        private readonly IWebHostEnvironment _webHostEnvironment;

        public MyLoginModel(IAuthenticationSchemeProvider schemeProvider,
            IOptions<AbpAccountOptions> accountOptions,
            IOptions<IdentityOptions> identityOptions,
            IdentityDynamicClaimsPrincipalContributorCache identityDynamicClaimsPrincipalContributorCache,
            IAbpTenantAppService tenantAppService,
            IWebHostEnvironment webHostEnvironment)
            : base(schemeProvider, accountOptions, identityOptions, identityDynamicClaimsPrincipalContributorCache, webHostEnvironment)
        {
            _tenantAppService = tenantAppService;
            _webHostEnvironment = webHostEnvironment;
        }

        public override async Task<IActionResult> OnGetAsync()
        {
            if (_webHostEnvironment.IsDevelopment())
            {
                FindTenantResultDto tenant = await _tenantAppService.FindTenantByNameAsync("Demo");
                ViewData["TenantId"] = tenant.TenantId;
            }
            return await base.OnGetAsync();
        }
    }
}