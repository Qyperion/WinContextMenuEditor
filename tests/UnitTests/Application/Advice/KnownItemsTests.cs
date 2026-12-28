using AwesomeAssertions;

using WinContextMenuEditor.Application.Advice;
using WinContextMenuEditor.Application.Catalog;
using WinContextMenuEditor.Application.Changes;
using WinContextMenuEditor.Domain;
using WinContextMenuEditor.UnitTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.UnitTests.Application.Advice;

public class KnownItemsTests
{
    private readonly FakeSystem _system = new();

    public KnownItemsTests() => _system.Registry.Add(@"HKCU\Software").Add(@"HKLM\Software");

    public static TheoryData<string, string> Suggested => new(MenuFact.Suggested.Select(entry => (entry.Known, entry.Fact.ToString())));

    public static TheoryData<string> NotSuggested => [.. MenuFact.NotSuggested.Select(fact => fact.ToString())];

    [Theory]
    [MemberData(nameof(Suggested))]
    public void KnownItem_IsRecognisedByEachOfItsSigns_AndTakenForNoOther(string known, string fact)
    {
        // Act
        var item = ItemOf(MenuFact.Suggested.Single(entry => entry.Fact.ToString() == fact).Fact);

        // Assert
        KnownItems.All.Where(other => other.Fits(item)).Select(other => other.Id).Should().Equal(known);
    }

    [Theory]
    [MemberData(nameof(NotSuggested))]
    public void ItemThatLooksLikeOne_OrIsWanted_IsTakenForNone(string fact)
    {
        // Act
        var item = ItemOf(MenuFact.NotSuggested.Single(entry => entry.ToString() == fact));

        // Assert
        KnownItems.All.Where(known => known.Fits(item)).Should().BeEmpty();
    }

    [Fact]
    public void EverySign_IsOneThatWasSeen()
    {
        // Arrange
        foreach (var (_, fact) in MenuFact.Suggested)
            fact.PutInto(_system);
        var items = AllItems().ToList();

        // Act
        var unseen = KnownItems.All.SelectMany(known => known.Signs.SelectMany(InEachPlace).Where(sign => !items.Exists(sign.Fits)).Select(sign => $"{known.Id}: {sign}"));

        // Assert
        unseen.Should().BeEmpty("what nobody has written down from a computer or a source may be anything");
        KnownItems.All.Should().OnlyContain(known => known.Signs.Count > 0).And.OnlyHaveUniqueItems(known => known.Id);

        static IEnumerable<ItemSign> InEachPlace(ItemSign sign) => sign is VerbSign { Places.Count: > 1 } verb ? verb.Places.Select(place => verb with { Places = [place] }) : [sign];
    }

    [Fact]
    public void WhatIsPickedFromTheStart_IsWhatHardlyAnyoneMisses()
    {
        // Act
        var picked = KnownItems.All.Where(known => known.Group is AdviceGroup.HardlyMissed).Select(known => known.Id);

        // Assert
        picked.Should().BeEquivalentTo(
            "AskCopilot", "AskMicrosoft365Copilot", "Clipchamp", "PhotosDesigner", "PhotosErase", "PhotosVisualSearch", "CastToDevice", "GiveAccess", "IncludeInLibrary",
            "TroubleshootCompatibility", "Paint3D", "Skype", "AmdSoftware", "NvidiaApp", "NvidiaControlPanel", "IntelGraphics", "WorkFolders");
    }

    [Theory]
    [InlineData("{B455F46E-E4AF-4035-B0A4-CF18D2F6F28E}")]
    [InlineData("{2F788D0F-1317-441B-86D2-4725301BD49D}")]
    [InlineData("{9AD244DF-E071-4B65-B741-2A4C5F52BF32}")]
    [InlineData("{5250E46F-BB09-D602-5891-F476DC89B700}")]
    [InlineData("{09799AFB-AD67-11D1-ABCD-00C04FC30936}")]
    [InlineData("{D969A300-E7FF-11D0-A93B-00A0C90F2719}")]
    public void ClassThatWindowsOrAnAppCannotDoWithout_IsInNoSign(string classId) =>
        KnownItems.All.SelectMany(known => known.Signs).Select(ClassOf).Should().NotContain(Guid.Parse(classId));

    [Fact]
    public void WhatIsTurnedOffByItsClass_IsTheClassOfAnAppAlone()
    {
        // Act
        var blocked = KnownItems.All.SelectMany(known => known.Signs).OfType<PackageSign>().Select(sign => sign.ClassId).OfType<Guid>();

        // Assert
        blocked.Select(ClassUses.Of).Should().OnlyContain(use => use == null, "what else Windows does with a class would be gone as well");
    }

    [Fact]
    public void NameThatEndsOpen_StandsForAnyEnd_ButAStarAloneForTheKeyOfAllFiles()
    {
        // Arrange
        var (ofAll, ofFolders) = (TestItems.Verb("Tool 2"), TestItems.Verb("Tool", MenuPlace.Directory));

        // Act
        bool[] fits = [new VerbSign("tool*").Fits(ofAll), new VerbSign("*2", "*").Fits(ofAll), new VerbSign("Tool").Fits(ofAll), new VerbSign("Tool", "*").Fits(ofFolders)];

        // Assert
        fits.Should().Equal(true, true, false, false);
    }

    private MenuItem ItemOf(MenuFact fact)
    {
        fact.PutInto(_system);
        return AllItems().Should().HaveCount(fact.ItemCount).And.Subject.First();
    }

    private IEnumerable<MenuItem> AllItems() => _system.ReadCatalog(new CatalogScope(HasAllTypes: true)).AllItems;

    private static Guid? ClassOf(ItemSign sign) => sign switch
    {
        PackageSign package => package.ClassId,
        ExtensionSign extension => extension.ClassId,
        VerbSign verb => verb.HandlerClassId,
        _ => null,
    };
}
