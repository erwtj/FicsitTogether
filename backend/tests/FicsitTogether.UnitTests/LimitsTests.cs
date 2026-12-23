using System.Data;
using System.Reflection;
using System.Text.RegularExpressions;
using FicsitTogether.DtoLib;

namespace FicsitTogether.UnitTests;

public class LimitsTests
{
    [Test]
    public void The_frontend_has_the_same_limits()
    {
        using var stream = typeof(LimitsTests).Assembly.GetManifestResourceStream("constraints.ts")!;
        var source = new StreamReader(stream).ReadToEnd();
        var frontend = Regex.Matches(source, @"export const (\w+) = ([\d *]+);").ToDictionary(
            match => match.Groups[1].Value.Replace("_", "").ToLowerInvariant(),
            match => Convert.ToInt32(new DataTable().Compute(match.Groups[2].Value, null)));

        var backend = typeof(Limits).GetFields(BindingFlags.Public | BindingFlags.Static).ToDictionary(
            field => field.Name.ToLowerInvariant(),
            field => (int)field.GetRawConstantValue()!);

        backend.ShouldBe(frontend, ignoreOrder: true);
    }
}
