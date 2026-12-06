using Application.Core.PatientAdmission_core;
using Application.Common.Exceptions;
using Xunit;
namespace Hemo.Admission.Tests;
public class ClinicalCaseNumberTests
{
    [Fact]
    public void UsesPersianYearInIranAndStableCodes()
    {
        // Noon is safely inside the requested local dates; no dependency on the CI host timezone.
        Assert.Equal("101-ICU-1404-",ClinicalCaseNumber.Prefix(101,"ICU",new DateTime(2026,1,1,12,0,0,DateTimeKind.Utc)));
        Assert.Equal("101-ICU-1405-",ClinicalCaseNumber.Prefix(101,"ICU",new DateTime(2026,12,1,12,0,0,DateTimeKind.Utc)));
        Assert.Throws<ServiceExeption>(()=>ClinicalCaseNumber.Prefix(101,"IC-U",DateTime.UtcNow));
        Assert.Throws<ServiceExeption>(()=>ClinicalCaseNumber.Prefix(0,"ICU",DateTime.UtcNow));
    }
}
