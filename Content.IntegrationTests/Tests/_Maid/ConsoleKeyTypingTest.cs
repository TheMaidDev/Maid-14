using Content.Client._Maid.UserInterface.ConsoleKeyTyping;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class ConsoleKeyTypingTest
{
    [Test]
    public async Task ConsoleKeyTypesLetterOnlyInText()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });

        await pair.Client.WaitAssertion(() =>
        {
            var line = new LineEdit();
            var text = new TextEdit();
            var console = new DebugConsole();
            var command = console.CommandBar;

            Assert.Multiple(() =>
            {
                // Russian layout.
                Assert.That(ConsoleKeyTypingUIController.ShouldTypeLetter("Ё", line), Is.True);
                Assert.That(ConsoleKeyTypingUIController.ShouldTypeLetter("ё", text), Is.True);
                Assert.That(ConsoleKeyTypingUIController.ShouldTypeLetter("Ё", null), Is.False);
                Assert.That(ConsoleKeyTypingUIController.ShouldTypeLetter("Ё", new Button()), Is.False);

                // English layout.
                Assert.That(ConsoleKeyTypingUIController.ShouldTypeLetter("`", line), Is.False);
                Assert.That(ConsoleKeyTypingUIController.ShouldTypeLetter("`", text), Is.False);

                // The console itself: an empty line is closed, a typed one gets the letter.
                Assert.That(ConsoleKeyTypingUIController.ShouldTypeLetter("Ё", command), Is.False);
                command.Text = "say ";
                Assert.That(ConsoleKeyTypingUIController.ShouldTypeLetter("Ё", command), Is.True);
                Assert.That(ConsoleKeyTypingUIController.ShouldTypeLetter("`", command), Is.False);
            });

            line.Orphan();
            text.Orphan();
            console.Orphan();
        });

        await pair.CleanReturnAsync();
    }
}
