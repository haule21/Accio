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

    [Fact]
    public void Cp949File_IsDecodedAsKorean()
    {
        var bytes = TextEncodings.Korean.GetBytes("select '한글';");
        Assert.Equal(TextEncodings.Korean.CodePage, TextEncodings.Detect(bytes).CodePage);
        Assert.Equal("select '한글';", TextEncodings.Decode(bytes));
    }

    [Fact]
    public void Utf8Bom_IsKeptAndStripped()
    {
        var bytes = new System.Text.UTF8Encoding(true).GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes("가")).ToArray();
        var encoding = TextEncodings.Detect(bytes);
        Assert.NotEmpty(encoding.GetPreamble());
        Assert.Equal("가", TextEncodings.Decode(bytes, encoding));
        Assert.Empty(TextEncodings.Detect(System.Text.Encoding.UTF8.GetBytes("가")).GetPreamble());
    }

    [Fact]
    public void Settings_DefaultsMatchProductDecision()
    {
        var settings = new Accio.Models.AppState().Settings;
        Assert.True(settings.UseSeparatorComments);
        Assert.False(settings.CopyOnDoubleClick);
        Assert.True(settings.MultiSelect);
        var old = System.Text.Json.JsonSerializer.Deserialize<Accio.Models.AppState>("{\"LastRootPath\":\"C:\\\\q\"}")!;
        Assert.True(old.Settings.UseSeparatorComments);
        Assert.True(old.Settings.MultiSelect);
    }

    [Fact]
    public void CombinedQuery_WithoutSeparators_HasNoCommentHeader()
    {
        var root = Path.Combine(Path.GetTempPath(), "accio-sep-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var a = Path.Combine(root, "a.sql");
            var b = Path.Combine(root, "b.sql");
            File.WriteAllText(a, "select 1;");
            File.WriteAllText(b, "select 2;");
            var service = new Accio.Services.OsGit.ClipboardService();
            Assert.Equal("select 1;\n\nselect 2;", service.BuildCombinedQuery(new[] { a, b }, root, withSeparators: false));
            Assert.Contains("-- [a.sql]", service.BuildCombinedQuery(new[] { a, b }, root));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void SavedWindowOffAllScreens_IsNotUsed()
    {
        Assert.False(Accio.Forms.MainPopupForm.IsVisibleOnAnyScreen(System.Drawing.Rectangle.Empty));
        Assert.False(Accio.Forms.MainPopupForm.IsVisibleOnAnyScreen(new System.Drawing.Rectangle(-50000, -50000, 360, 480)));
        var area = System.Windows.Forms.Screen.PrimaryScreen!.WorkingArea;
        Assert.True(Accio.Forms.MainPopupForm.IsVisibleOnAnyScreen(new System.Drawing.Rectangle(area.X + 10, area.Y + 10, 360, 480)));
    }

    [Fact]
    public void FilterNode_KeepsMatchingFilesWithParentFolders()
    {
        Accio.Models.QueryNode N(string rel, bool dir, params Accio.Models.QueryNode[] kids) => new()
        {
            Name = rel.Length == 0 ? "root" : rel.Split('/').Last(),
            RelativePath = rel,
            IsDirectory = dir,
            Children = kids.ToList(),
        };
        var root = N("", true,
            N("MSSQL", true, N("MSSQL/조회", true, N("MSSQL/조회/사용자목록.sql", false)), N("MSSQL/락.sql", false)),
            N("Oracle", true, N("Oracle/공간.sql", false)));

        var hit = QueryTreeView.FilterNode(root, "사용자")!;
        Assert.Equal("MSSQL", Assert.Single(hit.Children).Name);
        Assert.Equal("사용자목록.sql", Assert.Single(Assert.Single(hit.Children[0].Children).Children).Name);

        var folder = QueryTreeView.FilterNode(root, "oracle")!;
        Assert.Equal("공간.sql", Assert.Single(Assert.Single(folder.Children).Children).Name);

        Assert.Empty(QueryTreeView.FilterNode(root, "없는이름")!.Children);
    }
}
