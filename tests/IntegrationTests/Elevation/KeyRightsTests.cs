using AwesomeAssertions;

using WinContextMenuEditor.Elevation;
using WinContextMenuEditor.IntegrationTests.TestSupport;

using Xunit;

namespace WinContextMenuEditor.IntegrationTests.Elevation;

public class KeyRightsTests
{
    private const string User = "S-1-5-21-1-2-3-1001";

    [Theory]
    [InlineData(ForeignKeys.RightsOfWindows)]
    [InlineData("O:SYG:SYD:AI(A;ID;KR;;;BU)(A;CIIOID;GR;;;BU)(A;ID;KA;;;BA)(A;CIIOID;GA;;;BA)(A;ID;KA;;;SY)(A;CIIOID;GA;;;CO)(A;ID;KR;;;AC)")]
    [InlineData("O:BAG:BAD:(D;;KA;;;BU)(A;;KA;;;BA)")]
    public void RightsOfAdministratorsOnly_AreKept(string rights) => KeyRights.KeepOthersOut(rights).Should().BeTrue();

    [Theory]
    [InlineData($"O:{User}G:BAD:(A;;KA;;;BA)")] // an owner may change the rights
    [InlineData("O:BAG:BAD:(A;;KA;;;WD)")]
    [InlineData("O:BAG:BAD:(A;;KW;;;BU)")]
    [InlineData("O:BAG:BAD:(A;;WD;;;BU)")] // the right to change the rights
    [InlineData("O:BAG:BAD:(A;;GW;;;AU)")]
    [InlineData("O:BAG:BAD:(A;;KA;;;CO)")]
    [InlineData("O:BAG:BAD:(XA;;KA;;;WD;(1 == 1))")]
    [InlineData("O:BAG:BA")] // no list at all is open to everyone
    [InlineData("O:BAG:BAD:NO_ACCESS_CONTROL")]
    [InlineData("G:BAD:(A;;KA;;;BA)")]
    [InlineData("nonsense")]
    [InlineData("")]
    [InlineData(null)]
    public void OtherRights_AreNot(string? rights) => KeyRights.KeepOthersOut(rights).Should().BeFalse();
}
