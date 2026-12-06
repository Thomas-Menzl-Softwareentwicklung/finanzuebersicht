using Finanzuebersicht.Presentation.Services;

namespace Finanzuebersicht.Tests.Services;

public class ModalDismissStackTests
{
    private static Func<Task> Handler() => () => Task.CompletedTask;

    [Fact]
    public void Current_IsTopmostHandler()
    {
        var sut = new ModalDismissStack();
        var form = Handler();
        var pro = Handler();

        sut.Push(form);
        sut.Push(pro);

        Assert.Same(pro, sut.Current);
    }

    [Fact]
    public void DisposingTop_RestoresPreviousHandler()
    {
        var sut = new ModalDismissStack();
        var form = Handler();
        sut.Push(form);
        var proRegistration = sut.Push(Handler());

        proRegistration.Dispose();

        Assert.Same(form, sut.Current);
    }

    [Fact]
    public void DisposingCoveredHandler_KeepsTopHandler()
    {
        // Create form settles while the Pro sheet is on top: Escape must still close the Pro sheet.
        var sut = new ModalDismissStack();
        var formRegistration = sut.Push(Handler());
        var pro = Handler();
        sut.Push(pro);

        formRegistration.Dispose();

        Assert.Same(pro, sut.Current);
    }

    [Fact]
    public void DisposeTwice_IsHarmless_AndEmptyStackHasNoHandler()
    {
        var sut = new ModalDismissStack();
        var registration = sut.Push(Handler());

        registration.Dispose();
        registration.Dispose();

        Assert.Null(sut.Current);
    }
}
