using Bagger.Core.Diagnostics;

namespace Bagger.Core.Tests;

[TestClass]
public sealed class BuildVersionTests
{
    [TestMethod]
    public void ToDisplay_Release_DropsCommitHash()
    {
        Assert.AreEqual("0.2.0", BuildVersion.ToDisplay("0.2.0+5b5456a66d41537f6350c4a118b0a063ac79b077"));
    }

    [TestMethod]
    public void ToDisplay_ReleaseWithoutHash_IsUnchanged()
    {
        Assert.AreEqual("1.4.2", BuildVersion.ToDisplay("1.4.2"));
    }

    [TestMethod]
    public void ToDisplay_DevelopmentBuild_KeepsLabelAndShortHash()
    {
        Assert.AreEqual("0.3.0-dev+5b5456a", BuildVersion.ToDisplay("0.3.0-dev+5b5456a66d41537f6350c4a118b0a063ac79b077"));
    }

    [TestMethod]
    public void ToDisplay_DevelopmentBuildWithShortHash_KeepsWholeHash()
    {
        Assert.AreEqual("0.0.0-dev+abc", BuildVersion.ToDisplay("0.0.0-dev+abc"));
    }

    [TestMethod]
    public void ToDisplay_DevelopmentBuildWithoutHash_KeepsLabel()
    {
        Assert.AreEqual("0.3.0-dev", BuildVersion.ToDisplay("0.3.0-dev"));
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("  ")]
    public void ToDisplay_Missing_IsUnknown(string? informationalVersion)
    {
        Assert.AreEqual(BuildVersion.Unknown, BuildVersion.ToDisplay(informationalVersion));
    }
}
