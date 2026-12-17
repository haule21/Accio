using Accio.Controls;
using Accio.Services.Core;
using Xunit;

namespace Accio.Tests;

public class TreeViewTests
{
    [Theory]
    [InlineData("", 0)]
    [InlineData("a", 1)]
    [InlineData("a\n", 1)]
    [InlineData("a\nb", 2)]
    [InlineData("a\r\nb\r\n", 2)]
    public void CountLines_CountsLastLineWithoutNewline(string text, int expected)
    {
        Assert.Equal(expected, QueryTreeView.CountLines(text));
    }

    [Fact]
    public void FormatSize_UsesKbBelowOneMb()
    {
        Assert.Equal("512 KB", QueryTreeView.FormatSize(512 * 1024));
        Assert.Equal("2.5 MB", QueryTreeView.FormatSize(5 * 512 * 1024));
    }

    [Fact]
    public void EveryAllowedExtension_HasItsOwnIcon()
    {
        foreach (var ext in FileTreeService.AllowedExtensions)
        {
            Assert.Equal("ext" + ext, TreeIcons.ForFile("query" + ext.ToUpperInvariant()));
        }
        Assert.Equal(TreeIcons.File, TreeIcons.ForFile("noext"));
    }
}
