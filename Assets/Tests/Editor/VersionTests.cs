using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

// Every place the game states its version agrees with Project Settings > Player > Version.
public class VersionTests
{
    [Test]
    public void Version_IsMajorMinorPatch()
    {
        Assert.That(PlayerSettings.bundleVersion, Does.Match(@"^\d+\.\d+\.\d+$"));
        Assert.That(Application.version, Is.EqualTo(PlayerSettings.bundleVersion));
    }

    [Test]
    public void MacBuildNumber_MatchesTheVersion()
    {
        // Finder shows the Mac app's version as "Version (build number)".
        Assert.That(PlayerSettings.macOS.buildNumber, Is.EqualTo(PlayerSettings.bundleVersion));
    }

    [Test]
    public void MainMenuPlaceholder_MatchesTheVersion()
    {
        // VersionDisplay replaces this text at runtime; the scene's copy is what the editor shows.
        string scene = File.ReadAllText("Assets/Scenes/MainMenu.unity");
        MatchCollection versions = Regex.Matches(scene, @"m_text: (v\d+\.\d+\.\d+)\s*$", RegexOptions.Multiline);
        Assert.That(versions.Count, Is.EqualTo(1), "The main menu has one version label.");
        Assert.That(versions[0].Groups[1].Value, Is.EqualTo("v" + PlayerSettings.bundleVersion));
    }
}
