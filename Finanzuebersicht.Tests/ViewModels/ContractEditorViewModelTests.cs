using System.Globalization;
using Finanzuebersicht.Models;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Resources.Strings;
using Finanzuebersicht.Tests.TestHelpers;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Tests.ViewModels;

public class ContractEditorViewModelTests
{
    private static readonly DateTime Today = new(2026, 12, 10);

    private static ContractEditorViewModel CreateSut(bool remindersAvailable = true)
    {
        var loc = Substitute.For<ILocalizationService>();
        loc.GetString(Arg.Any<string>()).Returns(call => call.ArgAt<string>(0));
        loc.GetString(Arg.Any<string>(), Arg.Any<object[]>()).Returns(call =>
            call.ArgAt<string>(0) + " " + string.Join(" ", call.ArgAt<object[]>(1)));
        return new ContractEditorViewModel(loc, new FixedClock(Today)) { RemindersAvailable = remindersAvailable };
    }

    private static ContractTerms Sample(int renewal = 12, int reminder = 14) => new()
    {
        MinimumTermEnd = new DateTime(2027, 3, 31),
        NoticePeriod = 3,
        NoticePeriodUnit = NoticePeriodUnit.Months,
        RenewalMonths = renewal,
        CancellationReminderDays = reminder
    };

    private static string D(int y, int m, int d) => new DateTime(y, m, d).ToString("d", CultureInfo.CurrentCulture);

    [Fact]
    public void ResetForCreate_DefaultsWhenSwitchedOn()
    {
        var sut = CreateSut();
        sut.ResetForCreate(new DateTime(2024, 5, 1), canEdit: true);
        Assert.False(sut.HasContract);

        sut.HasContract = true;

        // 01.05.2024 + 12 months − 1 day = 30.04.2025 (past) → rolled forward to 30.04.2027
        Assert.Equal(new DateTime(2027, 4, 30), sut.MinimumTermEnd);
        Assert.Equal("3", sut.NoticePeriodText);
        Assert.Equal(NoticePeriodUnit.Months, sut.SelectedNoticeUnit?.Value);
        Assert.Equal(12, sut.SelectedRenewal?.Months);
        Assert.Equal(14, sut.SelectedReminder?.Days);
        Assert.True(sut.IsEditable);
    }

    [Fact]
    public void Load_ContractFillsFields()
    {
        var sut = CreateSut();

        sut.Load(Sample(), new DateTime(2026, 1, 1), canEdit: true);

        Assert.True(sut.HasContract);
        Assert.Equal(new DateTime(2027, 3, 31), sut.MinimumTermEnd);
        Assert.Equal("3", sut.NoticePeriodText);
        Assert.Equal(NoticePeriodUnit.Months, sut.SelectedNoticeUnit?.Value);
        Assert.Equal(12, sut.SelectedRenewal?.Months);
        Assert.Equal(14, sut.SelectedReminder?.Days);
    }

    [Fact]
    public void Load_ContractWithOffListValues_KeepsThem()
    {
        var sut = CreateSut();

        sut.Load(Sample(renewal: 18, reminder: 10), new DateTime(2026, 1, 1), canEdit: true);

        Assert.Equal(18, sut.SelectedRenewal?.Months);
        Assert.Contains(sut.RenewalOptions, o => o.Months == 18);
        Assert.Equal(10, sut.SelectedReminder?.Days);
        Assert.True(sut.TryBuild(out var terms, out _));
        Assert.Equal(18, terms!.RenewalMonths);
        Assert.Equal(10, terms.CancellationReminderDays);
    }

    [Fact]
    public void WithoutNotifications_PromisesNoReminderAndKeepsTheStoredDays()
    {
        var sut = CreateSut(remindersAvailable: false);
        sut.Load(Sample(), new DateTime(2026, 1, 1), canEdit: true);

        Assert.Equal($"{ResourceKeys.Lbl_VertragLetzterTag} {D(2026, 12, 31)}", sut.DeadlineText);
        Assert.False(sut.ShowReminderOffHint);
        Assert.True(sut.TryBuild(out var terms, out _));
        Assert.Equal(14, terms!.CancellationReminderDays);
    }

    [Fact]
    public void DeadlineText_UpdatesOnChange()
    {
        var sut = CreateSut();
        sut.Load(Sample(), new DateTime(2026, 1, 1), canEdit: true);

        Assert.Contains($"{ResourceKeys.Lbl_VertragLetzterTag} {D(2026, 12, 31)}", sut.DeadlineText);
        Assert.Contains($"{ResourceKeys.Lbl_VertragErinnerungAm} {D(2026, 12, 17)}", sut.DeadlineText);

        sut.NoticePeriodText = "1";

        Assert.Contains($"{ResourceKeys.Lbl_VertragLetzterTag} {D(2027, 2, 28)}", sut.DeadlineText);
    }

    [Fact]
    public void DeadlineText_MonthlyAfterTerm_ShowsAnyTime()
    {
        var sut = CreateSut();
        var terms = Sample(renewal: 0, reminder: 0);
        terms.MinimumTermEnd = new DateTime(2025, 1, 31);
        terms.NoticePeriod = 1;

        sut.Load(terms, new DateTime(2024, 2, 1), canEdit: true);

        Assert.StartsWith(ResourceKeys.Lbl_VertragJederzeit, sut.DeadlineText);
        Assert.Contains(ResourceKeys.Lbl_VertragFristMonat, sut.DeadlineText);
    }

    [Fact]
    public void ToggleOffAndOn_KeepsEnteredValues()
    {
        var sut = CreateSut();
        sut.ResetForCreate(new DateTime(2026, 6, 1), canEdit: true);
        sut.HasContract = true;
        sut.NoticePeriodText = "6";
        sut.MinimumTermEnd = new DateTime(2028, 1, 31);

        sut.HasContract = false;
        sut.HasContract = true;

        Assert.Equal("6", sut.NoticePeriodText);
        Assert.Equal(new DateTime(2028, 1, 31), sut.MinimumTermEnd);
    }

    [Fact]
    public void TryBuild_SwitchOff_ReturnsNull()
    {
        var sut = CreateSut();
        sut.Load(Sample(), new DateTime(2026, 1, 1), canEdit: true);
        sut.HasContract = false;

        Assert.True(sut.TryBuild(out var terms, out var error));
        Assert.Null(terms);
        Assert.Null(error);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("")]
    [InlineData("100")]
    [InlineData("abc")]
    public void TryBuild_NoticePeriodInvalid_ReturnsError(string text)
    {
        var sut = CreateSut();
        sut.Load(Sample(), new DateTime(2026, 1, 1), canEdit: true);
        sut.NoticePeriodText = text;

        Assert.False(sut.TryBuild(out _, out var error));
        Assert.Equal(ResourceKeys.Err_VertragFrist, error);
        Assert.Equal(string.Empty, sut.DeadlineText);
    }

    [Fact]
    public void TryBuild_TermEndBeforeStart_ReturnsError()
    {
        var sut = CreateSut();
        sut.Load(Sample(), new DateTime(2026, 1, 1), canEdit: true);
        sut.Startdatum = new DateTime(2027, 6, 1);

        Assert.False(sut.TryBuild(out _, out var error));
        Assert.Equal(ResourceKeys.Err_VertragLaufzeitVorStart, error);
    }

    [Fact]
    public void Load_WithoutPro_WithContract_ShowsReadOnly()
    {
        var sut = CreateSut();

        sut.Load(Sample(), new DateTime(2026, 1, 1), canEdit: false);

        Assert.True(sut.ShowReadOnly);
        Assert.False(sut.IsEditable);
        Assert.False(sut.IsLocked);
        Assert.True(sut.HasContract);
        Assert.Contains(D(2026, 12, 31), sut.DeadlineText);
    }

    [Fact]
    public void Load_WithoutPro_WithoutContract_IsLocked()
    {
        var sut = CreateSut();

        sut.Load(null, new DateTime(2026, 1, 1), canEdit: false);

        Assert.True(sut.IsLocked);
        Assert.False(sut.ShowReadOnly);
        Assert.False(sut.IsEditable);
        Assert.False(sut.HasContract);
    }

    [Fact]
    public void Load_BrokenContract_DoesNotThrow()
    {
        var sut = CreateSut();

        var ex = Record.Exception(() => sut.Load(
            new ContractTerms { MinimumTermEnd = default, NoticePeriod = 1, NoticePeriodUnit = NoticePeriodUnit.Months, RenewalMonths = 12 },
            new DateTime(2026, 1, 1), canEdit: true));

        Assert.Null(ex);
        Assert.Equal(string.Empty, sut.DeadlineText);
    }

    [Fact]
    public void RemindersOff_NoPromiseButHint()
    {
        var sut = CreateSut();
        sut.Load(Sample(), new DateTime(2026, 1, 1), canEdit: true);
        Assert.Contains(ResourceKeys.Lbl_VertragErinnerungAm, sut.DeadlineText);
        Assert.False(sut.ShowReminderOffHint);

        sut.RemindersActive = false;

        Assert.Contains(ResourceKeys.Lbl_VertragLetzterTag, sut.DeadlineText);
        Assert.DoesNotContain(ResourceKeys.Lbl_VertragErinnerungAm, sut.DeadlineText);
        Assert.True(sut.ShowReminderOffHint);

        sut.SelectedReminder = sut.ReminderOptions.Single(o => o.Days == 0);
        Assert.False(sut.ShowReminderOffHint);
    }

    [Fact]
    public void RemindersOff_ReadOnlyWithoutPro_NoPromiseAndNoHint()
    {
        var sut = CreateSut();
        sut.Load(Sample(), new DateTime(2026, 1, 1), canEdit: false);

        sut.RemindersActive = false;

        Assert.DoesNotContain(ResourceKeys.Lbl_VertragErinnerungAm, sut.DeadlineText);
        Assert.False(sut.ShowReminderOffHint);
    }
}
