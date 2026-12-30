using System.Xml.Linq;
using Advisor.Core;
using Xunit;

namespace Advisor.Core.Tests;

public sealed class CoreBoundaryTests
{
    [Fact]
    public void Core_identifies_itself()
    {
        Assert.Equal("Advisor.Core", CoreLibrary.Name);
    }

    [Fact]
    public void Core_has_no_infrastructure_references()
    {
        var projectPath = Path.Combine(FindRepositoryRoot(), "src", "Advisor.Core", "Advisor.Core.csproj");
        var project = XDocument.Load(projectPath);
        Assert.DoesNotContain(
            project.Descendants(),
            element => element.Name.LocalName is "PackageReference" or "ProjectReference" or "FrameworkReference");

        var referencedAssemblies = typeof(CoreLibrary).Assembly
            .GetReferencedAssemblies()
            .Select(name => name.Name ?? string.Empty)
            .ToArray();

        Assert.DoesNotContain(
            referencedAssemblies,
            name => name.StartsWith("Microsoft.AspNetCore", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("Microsoft.Data.SqlClient", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("Npgsql", StringComparison.OrdinalIgnoreCase)
                || name.Equals("System.Net.Http", StringComparison.OrdinalIgnoreCase));
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Advisor.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate the repository root from the test output directory.");
    }
}
