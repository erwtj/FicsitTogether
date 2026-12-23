using FicsitTogether.Core.Collaboration;
using FicsitTogether.Core.Collaboration.Yjs;

namespace FicsitTogether.UnitTests.Collaboration;

public class YjsValidatorTests
{
    private static readonly byte[][] Updates =
    [
        YjsMessages.AddRecipe, YjsMessages.AddSink, YjsMessages.AddEdge, YjsMessages.SetName, YjsMessages.DeleteSink, YjsMessages.Everything,
    ];

    [Test]
    public void Messages_of_the_editor_are_valid()
    {
        foreach (var update in Updates) Should.NotThrow(() => YjsValidator.ValidateUpdate(update));
        Should.NotThrow(() => YjsValidator.ValidateStateVector(YjsMessages.StateVector));
        Should.NotThrow(() => YjsValidator.ValidateStateVector([0]));
    }

    // Each of these makes the native library use gigabytes of memory, or stops the process
    [TestCase("ffffffff07", TestName = "A huge number of clients")]
    [TestCase("01ffffffff07010000", TestName = "A huge number of items")]
    [TestCase("0101010008010161ffffffff0778", TestName = "A huge number of values")]
    [TestCase("010101000801016101770361006200", TestName = "A null character in a text")]
    public void Dangerous_updates_are_refused(string hex) =>
        Should.Throw<InvalidYjsMessageException>(() => YjsValidator.ValidateUpdate(Convert.FromHexString(hex)));

    [TestCase("", TestName = "Nothing at all")]
    [TestCase("000000", TestName = "Something after the end")]
    [TestCase("010101000701016100" + "00", TestName = "A shared type inside a map")]
    [TestCase("0101010008010161" + "01" + "05" + "00", TestName = "An unknown type of value")]
    [TestCase("0101010008010161" + "00" + "00", TestName = "An empty item")]
    public void Invalid_updates_are_refused(string hex) =>
        Should.Throw<InvalidYjsMessageException>(() => YjsValidator.ValidateUpdate(Convert.FromHexString(hex)));

    [Test]
    public void Deeply_nested_values_are_refused()
    {
        // An array in an array in an array, which would use up the stack
        byte[] update = [1, 1, 1, 0, 8, 1, 1, (byte)'a', 1, .. Enumerable.Repeat(new byte[] { 117, 1 }, 100_000).SelectMany(x => x), 126, 0];

        Should.Throw<InvalidYjsMessageException>(() => YjsValidator.ValidateUpdate(update)).Message.ShouldContain("nested");
    }

    [TestCase("ffffffff07")]
    [TestCase("")]
    [TestCase("0101")]
    public void Invalid_state_vectors_are_refused(string hex) =>
        Should.Throw<InvalidYjsMessageException>(() => YjsValidator.ValidateStateVector(Convert.FromHexString(hex)));

    /// <summary>The native library can take down the whole process, so this test stops the test run when it fails.</summary>
    [Test]
    public void Damaged_messages_never_crash([Range(1, 4)] int seed)
    {
        var random = new Random(seed);
        var refused = 0;

        for (var round = 0; round < 2_000; round++)
        {
            using var document = new ProjectDocument(null);
            document.Apply(YjsMessages.AddRecipe);

            for (var i = 0; i < 5; i++)
            {
                var message = (byte[])Updates[random.Next(Updates.Length)].Clone();
                for (var changes = random.Next(1, 4); changes > 0; changes--)
                {
                    message[random.Next(message.Length)] = (byte)random.Next(256);
                }

                try
                {
                    document.Apply(message);
                    document.RemoveDanglingEdges();
                    document.Read();
                }
                catch (InvalidYjsMessageException)
                {
                    refused++;
                }
            }
        }

        refused.ShouldBeGreaterThan(0);
    }
}
