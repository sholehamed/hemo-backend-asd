using System.Text;
using Application.Common.Exceptions;
using Microsoft.Extensions.Configuration;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Application.Repository.Webservice;

public class Shahkar
{
    private readonly IConfiguration? configuration;
    public Shahkar(IConfiguration? configuration=null) => this.configuration=configuration;
    public bool Enabled => configuration?.GetValue<bool>("ExternalServices:Shahkar:Enabled",true) ?? true;
    // Only the authenticated administrative creation path may opt out.
    public Task<bool> CheckForProvisioning(string nationalCode,string mobile,bool allowDisabled)
        => !Enabled&&allowDisabled ? Task.FromResult(true) : CheckMobile(nationalCode,mobile);
    public async Task<bool> CheckMobile(string MelliCode, string Mobile)
    {
        if(!Enabled)throw new ServiceExeption("استعلام شاهکار غیرفعال است.");
        try
        {
            using (var client = new HttpClient { Timeout=TimeSpan.FromSeconds(15) })
            {
                if (!Mobile.StartsWith("0"))
                {
                    Mobile = "0" + Mobile;
                }
        
        
                // client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("bearer", Token);
                Random random = new Random();
        
                JObject jobject = new JObject();
                jobject["serviceType"] = "2";
                jobject["identificationType"] = "0";
                jobject["identificationNo"] = MelliCode;
                jobject["requestId"] = "0519" + DateTime.Now.ToString("yyyyMMddHHmmss") +
                                       random.Next(000000, 999999).ToString();
                jobject["serviceNumber"] = Mobile;
        
        
                Newtonsoft.Json.Linq.JObject webserviceInput = new Newtonsoft.Json.Linq.JObject();
                webserviceInput["WebserviceGkey"] = 130;
                webserviceInput["json"] = JsonConvert.SerializeObject(jobject);
        
        
                string json = JsonConvert.SerializeObject(webserviceInput);
        
                StringContent content = new StringContent(json, Encoding.UTF8, "application/json");
                var PostResult = await client.PostAsync("https://amalkardgw.aro.gov.ir/Get", content);
                PostResult.EnsureSuccessStatusCode();
                string JsonResult = await PostResult.Content.ReadAsStringAsync();
        
                JObject Res = JObject.Parse(JsonResult);
        
                return "200" == Res["result"]?["data"]?["response"]?.ToString();
            }
        }
        catch (Exception)
        {
            throw new ServiceExeption("وب سرویس استعلام شماره موبایل در دسترس نمی باشد لطفا بعدا مراجعه فرمایید");
        }
    }
    
    
}