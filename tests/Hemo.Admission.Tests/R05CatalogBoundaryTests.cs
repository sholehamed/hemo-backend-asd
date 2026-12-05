using Application.Core.BloodBank_core;
using Application.Core.Quality_core;
using Domain.Entities;
using Xunit;

namespace Hemo.Admission.Tests;

public class R05CatalogBoundaryTests
{
    private static readonly DateTimeOffset Occurred = new(2025, 1, 1, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("Morning", true)]
    [InlineData("Evening", true)]
    [InlineData("Night", true)]
    [InlineData("Other", true)]
    [InlineData("CustomShift", false)]
    [InlineData("", false)]
    public void QcShiftRemainsAValidatedCode(string shift, bool expected)
    {
        Assert.Equal(expected, QualityValidation.Header("Qc", "QC", "Ward", Occurred,
            new QualityHeader(Shift: shift, Operator: "Operator")));
    }

    [Fact]
    public void HistoricalTrainingShiftAndAuditLabelsRemainFreeText()
    {
        Assert.True(QualityValidation.Line("Training", "Attendance",
            new QualityLineData(PersonnelCode: "P01", Ward: "Legacy ward", Shift: "Local shift", Attendance: "Present"),
            Guid.NewGuid(), null, Occurred.UtcDateTime));
        Assert.True(QualityValidation.Header("Audit", "Audit", "Legacy ward", Occurred,
            new QualityHeader(Checklist: "Local checklist v1", Auditor: "Auditor")));
        Assert.True(QualityValidation.Line("Audit", "Local question",
            new QualityLineData(Clause: "Local clause", Score: 2), null, null, Occurred.UtcDateTime));
    }

    [Theory]
    [InlineData("Accepted", true)]
    [InlineData("Rejected", true)]
    [InlineData("Pending", true)]
    [InlineData("CustomResult", false)]
    public void QcResultIsNotAnEditableCatalog(string result, bool expected)
    {
        var line = new QualityLineData(Lot: "LOT-1", Manufacturer: "Manufacturer",
            Expiry: Occurred.AddDays(1), PositiveExpected: "P", NegativeExpected: "N",
            PositiveObserved: "P", NegativeObserved: "N", Result: result, Notes: "Evidence");
        Assert.Equal(expected, QualityValidation.Line("Qc", "Reagent", line, null, null, Occurred.UtcDateTime));
    }

    [Fact]
    public void QcSubmissionStillRequiresResolvedResultsAndCorrectiveAction()
    {
        var header = new QualityHeader(Shift: "Morning", Operator: "Operator");
        Assert.False(QualityValidation.CanSubmit("Qc", header, [new QualityLineData(Result: "Pending")], Occurred.UtcDateTime));
        Assert.False(QualityValidation.CanSubmit("Qc", header, [new QualityLineData(Result: "Rejected")], Occurred.UtcDateTime));
        Assert.True(QualityValidation.CanSubmit("Qc", header with { Nonconformance = "Evidence", CorrectiveAction = "Action" },
            [new QualityLineData(Result: "Rejected")], Occurred.UtcDateTime));
    }

    [Fact]
    public void OperationalCodesCannotBeReplacedByCustomLabels()
    {
        Assert.False(QualityRules.CanOperate(new HemoEquipment { Status = "CustomOperational" }, Occurred.UtcDateTime));
        Assert.False(QualityRules.CanRelease("CustomHold", false, true));
        Assert.Null(QualityRules.Next("CustomDraft", "Submit"));
        Assert.Null(BankRules.Next("CustomAvailable", "Reserve", false, false));
        Assert.Null(BankRules.Next(BankRules.Reserved, "Ready", true, false));
        Assert.Equal(BankRules.Ready, BankRules.Next(BankRules.Reserved, "Ready", true, true));
    }
}
