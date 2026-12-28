using AwesomeAssertions;

using WinContextMenuEditor.Application.AppMenus;
using WinContextMenuEditor.Desktop.Items;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Desktop;

public class EntryRowTests
{
    [Fact]
    public void RowsOfTheSameSwitches_StayTheSame_AndTellWhatIsSoNow()
    {
        // Arrange
        var rows = RowsOf(("Extract", true), ("Test", true));
        var row = rows[1];
        List<string?> told = [];
        row.PropertyChanged += (_, e) => told.Add(e.PropertyName);

        // Act
        var renewed = EntryRow.Renew(rows, [NewRow("Extract", isOn: true), NewRow("Test", isOn: false, isEnabled: false)]);

        // Assert
        renewed.Should().BeSameAs(rows, "the keyboard would be thrown out of a list that is made anew");
        renewed[1].Should().BeSameAs(row);
        (row.IsOn, row.IsEnabled).Should().Be((false, false));
        told.Should().Equal(nameof(EntryRow.IsOn), nameof(EntryRow.IsEnabled));
    }

    [Fact]
    public void RowOfASwitchThatIsGone_IsLeftOut()
    {
        // Act
        var renewed = EntryRow.Renew(RowsOf(("Extract", true), ("Test", true)), RowsOf(("Extract", false)));

        // Assert
        renewed.Should().ContainSingle().Which.Should().Match<EntryRow>(row => row.Name == "Extract" && !row.IsOn);
    }

    private static List<EntryRow> RowsOf(params (string Name, bool IsOn)[] rows) => [.. rows.Select(row => NewRow(row.Name, row.IsOn))];

    private static EntryRow NewRow(string name, bool isOn, bool isEnabled = true) =>
        new(new AppSwitch(name, @"Software\App", name, uint.MaxValue, On: 1, Missing: 1), name, hint: "", isOn, isEnabled);
}
