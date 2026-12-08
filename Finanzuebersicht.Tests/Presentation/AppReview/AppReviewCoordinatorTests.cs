using Finanzuebersicht.Models;
using Finanzuebersicht.Presentation.Services.AppReview;

namespace Finanzuebersicht.Tests.Presentation.AppReview;

public class AppReviewCoordinatorTests
{
    private static readonly DateTime Start = new(2027, 1, 1);
    private readonly Dictionary<string, string> _values = new();
    private readonly InMemoryFinanceStore _finance = new();
    private readonly IAppReviewService _service = Substitute.For<IAppReviewService>();
    private readonly FixedClock _clock = new(Start);

    public AppReviewCoordinatorTests()
    {
        _service.IsAvailable.Returns(true);
        _service.TryRequestReview().Returns(true);
        SetTransactions(AppReviewCoordinator.MinTransactions);
    }

    [Theory]
    [InlineData(13, 20, false)]
    [InlineData(14, 19, false)]
    [InlineData(14, 20, true)]
    public async Task Request_NeedsEnoughDaysAndTransactions(int days, int transactions, bool expected)
    {
        SetTransactions(transactions);
        var sut = Create();
        sut.TrackFirstUse();
        _clock.Set(Start.AddDays(days));

        Assert.Equal(expected, await sut.TryRequestAsync());

        _service.Received(expected ? 1 : 0).TryRequestReview();
    }

    [Fact]
    public async Task Request_IgnoresTransfersAndFutureTransactions()
    {
        _finance.SetTransactions(
        [
            .. Enumerable.Range(0, 19).Select(_ => new Transaction { Datum = Start }),
            new Transaction { Datum = Start, IsTransfer = true },
            new Transaction { Datum = Start.AddYears(1) }
        ]);

        Assert.False(await AfterTwoWeeks().TryRequestAsync());
    }

    [Fact]
    public async Task Request_HappensAtMostOncePerYear()
    {
        var sut = AfterTwoWeeks();
        Assert.True(await sut.TryRequestAsync());

        _clock.Set(Start.AddDays(14 + 364));
        Assert.False(await Create().TryRequestAsync());

        _clock.Set(Start.AddDays(14 + 365));
        Assert.True(await Create().TryRequestAsync());
    }

    [Fact]
    public async Task Request_WithoutRecordedFirstUse_StartsTheWaitingPeriod()
    {
        var sut = Create();

        Assert.False(await sut.TryRequestAsync());

        _clock.Set(Start.AddDays(14));
        Assert.True(await sut.TryRequestAsync());
    }

    [Fact]
    public async Task TrackFirstUse_KeepsTheFirstDate()
    {
        Create().TrackFirstUse();
        _clock.Set(Start.AddDays(14));
        var sut = Create();
        sut.TrackFirstUse();

        Assert.True(await sut.TryRequestAsync());
    }

    [Fact]
    public async Task Request_ThatCouldNotBeShown_IsNotCounted()
    {
        _service.TryRequestReview().Returns(false, true);
        var sut = AfterTwoWeeks();

        Assert.False(await sut.TryRequestAsync());
        Assert.True(await sut.TryRequestAsync());
    }

    [Fact]
    public async Task Request_IsNeverMadeWhenUnavailable()
    {
        _service.IsAvailable.Returns(false);

        Assert.False(await AfterTwoWeeks().TryRequestAsync());

        _service.DidNotReceive().TryRequestReview();
    }

    [Fact]
    public async Task OpenReviewPage_SuppressesTheRequestForAYear()
    {
        var sut = AfterTwoWeeks();

        await sut.OpenReviewPageAsync();

        await _service.Received(1).OpenReviewPageAsync();
        Assert.False(await sut.TryRequestAsync());
    }

    [Fact]
    public async Task OpenReviewPage_ThatFails_DoesNotSuppressTheRequest()
    {
        _service.OpenReviewPageAsync().Returns(Task.FromException(new InvalidOperationException()));
        var sut = AfterTwoWeeks();

        await Assert.ThrowsAsync<InvalidOperationException>(sut.OpenReviewPageAsync);

        Assert.True(await sut.TryRequestAsync());
    }

    private AppReviewCoordinator AfterTwoWeeks()
    {
        var sut = Create();
        sut.TrackFirstUse();
        _clock.Set(Start.AddDays(14));
        return sut;
    }

    private AppReviewCoordinator Create()
    {
        var settings = Substitute.For<ISettingsService>();
        settings.Get(Arg.Any<string>(), Arg.Any<string>())
            .Returns(call => _values.GetValueOrDefault(call.ArgAt<string>(0), call.ArgAt<string>(1)));
        settings.When(s => s.Set(Arg.Any<string>(), Arg.Any<string>()))
            .Do(call => _values[call.ArgAt<string>(0)] = call.ArgAt<string>(1));
        return new AppReviewCoordinator(_service, settings, _finance, _clock);
    }

    private void SetTransactions(int count)
        => _finance.SetTransactions([.. Enumerable.Range(0, count).Select(_ => new Transaction { Datum = Start })]);
}
