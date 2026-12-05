using Application.Common.Exceptions;
using Application.Repository.Webservice;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Hemo.Admission.Tests;

public class ExternalServiceFlagsTests
{
    private static IConfiguration Config(params (string Key,string Value)[] entries)
        =>new ConfigurationBuilder().AddInMemoryCollection(entries.ToDictionary(x=>x.Key,x=>(string?)x.Value)).Build();

    [Fact]
    public void MissingFlagsPreserveExistingEnabledDefaults()
    {
        var config=Config();
        Assert.True(new Shahkar(config).Enabled);
        Assert.True(new Sabtahval(config).Enabled);
        Assert.True(new SmsService(config).Enabled);
    }

    [Fact]
    public async Task DisabledShahkarAllowsOnlyExplicitAdministrativeProvisioning()
    {
        var config=Config(("ExternalServices:Shahkar:Enabled","false"));
        var shahkar=new Shahkar(config);
        Assert.False(shahkar.Enabled);
        // Null inputs deliberately prove that the configured administrative bypass
        // does not reach input processing or the external HTTP call.
        Assert.True(await shahkar.CheckForProvisioning(null!,null!,true));
        await Assert.ThrowsAsync<ServiceExeption>(()=>shahkar.CheckForProvisioning(null!,null!,false));
        await Assert.ThrowsAsync<ServiceExeption>(()=>shahkar.CheckMobile(null!,null!));
        Assert.True(new Sabtahval(config).Enabled);
        Assert.True(new SmsService(config).Enabled);
    }

    [Fact]
    public async Task DisabledIdentityLookupAndOtpDoNotFabricateSuccess()
    {
        var config=Config(("ExternalServices:Sabtahval:Enabled","false"),("ExternalServices:Sms:Enabled","false"));
        var registry=new Sabtahval(config);
        var sms=new SmsService(config);
        Assert.False(registry.Enabled);
        Assert.False(sms.Enabled);
        Assert.True(new Shahkar(config).Enabled);
        await Assert.ThrowsAsync<ServiceExeption>(()=>registry.GetUserInfo(null!,DateTime.MinValue));
        Assert.Throws<ServiceExeption>(()=>sms.EnsureEnabled());
        await Assert.ThrowsAsync<ServiceExeption>(()=>sms.SendOtpMessageAsync(0,0));
    }
}
