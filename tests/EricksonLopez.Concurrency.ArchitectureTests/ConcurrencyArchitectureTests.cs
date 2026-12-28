// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using AwesomeAssertions;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.Controllers;
using EricksonLopez.Concurrency.Dapper;
using EricksonLopez.Concurrency.MariaDb;
using EricksonLopez.Concurrency.Mediator;
using EricksonLopez.Concurrency.MySql;
using EricksonLopez.Concurrency.Oracle;
using EricksonLopez.Concurrency.PostgreSql;
using EricksonLopez.Concurrency.Result;
using EricksonLopez.Concurrency.SqlServer;
using EricksonLopez.Concurrency.Sqlite;
using Xunit;

namespace EricksonLopez.Concurrency.ArchitectureTests;

public sealed class ConcurrencyArchitectureTests
{
    private static readonly Assembly AbstractionsAssembly = typeof(IConcurrencyToken).Assembly;
    private static readonly Assembly CoreAssembly = typeof(ConcurrencyController).Assembly;
    private static readonly Assembly DapperAssembly = typeof(ConcurrencyDapperExtensions).Assembly;
    private static readonly Assembly PostgreSqlAssembly = typeof(PostgreSqlConcurrencyErrorClassifier).Assembly;
    private static readonly Assembly SqlServerAssembly = typeof(SqlServerErrorClassifier).Assembly;
    private static readonly Assembly MySqlAssembly = typeof(MySqlConcurrencyErrorClassifier).Assembly;
    private static readonly Assembly MariaDbAssembly = typeof(MariaDbConcurrencyErrorClassifier).Assembly;
    private static readonly Assembly OracleAssembly = typeof(OracleConcurrencyErrorClassifier).Assembly;
    private static readonly Assembly SqliteAssembly = typeof(SqliteConcurrencyErrorClassifier).Assembly;
    private static readonly Assembly ResultAssembly = typeof(ConcurrencyResultExtensions).Assembly;
    private static readonly Assembly MediatorAssembly = typeof(ConcurrencyBehavior<,>).Assembly;
    private static readonly Assembly TestingAssembly = typeof(EricksonLopez.Concurrency.Testing.FakeConcurrencyController).Assembly;
    private static readonly Assembly AspNetCoreAssembly = typeof(EricksonLopez.Concurrency.AspNetCore.Models.ConcurrencyProblemDetails).Assembly;

    private static readonly Assembly[] AllSourceAssemblies =
    [
        AbstractionsAssembly,
        CoreAssembly,
        DapperAssembly,
        PostgreSqlAssembly,
        SqlServerAssembly,
        MySqlAssembly,
        MariaDbAssembly,
        OracleAssembly,
        SqliteAssembly,
        ResultAssembly,
        MediatorAssembly,
        TestingAssembly,
        AspNetCoreAssembly
    ];

    [Fact]
    public void Abstractions_ShouldNotDependOn_CoreOrAdapters()
    {
        string[] referenced = AbstractionsAssembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToArray();
        referenced.Should().NotContain("EricksonLopez.Concurrency");

        AssertHasNoForbiddenDependencies(
            AbstractionsAssembly,
            "EricksonLopez.Concurrency.Controllers",
            "EricksonLopez.Concurrency.DependencyInjection",
            "EricksonLopez.Concurrency.Diagnostics",
            "EricksonLopez.Concurrency.Resolvers",
            "EricksonLopez.Concurrency.Dapper",
            "EricksonLopez.Concurrency.AspNetCore",
            "EricksonLopez.Concurrency.Testing",
            "EricksonLopez.Concurrency.PostgreSql",
            "EricksonLopez.Concurrency.SqlServer",
            "EricksonLopez.Concurrency.MySql",
            "EricksonLopez.Concurrency.MariaDb",
            "EricksonLopez.Concurrency.Oracle",
            "EricksonLopez.Concurrency.Sqlite",
            "EricksonLopez.Concurrency.Result",
            "EricksonLopez.Concurrency.Mediator",
            "Dapper",
            "Npgsql",
            "Microsoft.Data.SqlClient",
            "MySqlConnector",
            "Oracle.ManagedDataAccess",
            "Oracle.ManagedDataAccess.Client",
            "Microsoft.Data.Sqlite");
    }

    [Fact]
    public void Core_ShouldNotDependOn_DapperOrDialectsOrMediator()
    {
        AssertHasNoForbiddenDependencies(
            CoreAssembly,
            "EricksonLopez.Concurrency.Dapper",
            "EricksonLopez.Concurrency.AspNetCore",
            "EricksonLopez.Concurrency.Testing",
            "EricksonLopez.Concurrency.PostgreSql",
            "EricksonLopez.Concurrency.SqlServer",
            "EricksonLopez.Concurrency.MySql",
            "EricksonLopez.Concurrency.MariaDb",
            "EricksonLopez.Concurrency.Oracle",
            "EricksonLopez.Concurrency.Sqlite",
            "EricksonLopez.Concurrency.Result",
            "EricksonLopez.Concurrency.Mediator",
            "Dapper",
            "Npgsql",
            "Microsoft.Data.SqlClient",
            "MySqlConnector",
            "Oracle.ManagedDataAccess",
            "Oracle.ManagedDataAccess.Client",
            "Microsoft.Data.Sqlite");
    }

    [Fact]
    public void Dapper_ShouldNotDependOn_SpecificDatabaseDrivers()
    {
        AssertHasNoForbiddenDependencies(
            DapperAssembly,
            "EricksonLopez.Concurrency.PostgreSql",
            "EricksonLopez.Concurrency.SqlServer",
            "EricksonLopez.Concurrency.MySql",
            "EricksonLopez.Concurrency.MariaDb",
            "EricksonLopez.Concurrency.Oracle",
            "EricksonLopez.Concurrency.Sqlite",
            "Npgsql",
            "Microsoft.Data.SqlClient",
            "MySqlConnector",
            "Oracle.ManagedDataAccess",
            "Oracle.ManagedDataAccess.Client",
            "Microsoft.Data.Sqlite");
    }

    [Fact]
    public void DialectAdapters_ShouldNotDependOn_Dapper()
    {
        Assembly[] dialectAssemblies =
        [
            PostgreSqlAssembly,
            SqlServerAssembly,
            MySqlAssembly,
            MariaDbAssembly,
            OracleAssembly,
            SqliteAssembly
        ];

        foreach (Assembly asm in dialectAssemblies)
        {
            AssertHasNoForbiddenDependencies(
                asm,
                "EricksonLopez.Concurrency.Dapper",
                "Dapper");
        }
    }

    [Fact]
    public void ResultIntegration_ShouldNotDependOn_DapperOrDialects()
    {
        string[] referenced = ResultAssembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToArray();
        referenced.Should().NotContain("EricksonLopez.Concurrency");

        AssertHasNoForbiddenDependencies(
            ResultAssembly,
            "EricksonLopez.Concurrency.Controllers",
            "EricksonLopez.Concurrency.Dapper",
            "EricksonLopez.Concurrency.AspNetCore",
            "EricksonLopez.Concurrency.Mediator",
            "EricksonLopez.Concurrency.Testing",
            "EricksonLopez.Concurrency.PostgreSql",
            "EricksonLopez.Concurrency.SqlServer",
            "EricksonLopez.Concurrency.MySql",
            "EricksonLopez.Concurrency.MariaDb",
            "EricksonLopez.Concurrency.Oracle",
            "EricksonLopez.Concurrency.Sqlite",
            "Dapper",
            "Npgsql",
            "Microsoft.Data.SqlClient",
            "MySqlConnector",
            "Oracle.ManagedDataAccess",
            "Oracle.ManagedDataAccess.Client",
            "Microsoft.Data.Sqlite");
    }

    [Fact]
    public void AspNetCoreIntegration_ShouldOnlyDependOn_AbstractionsAndWeb()
    {
        string[] referenced = AspNetCoreAssembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToArray();
        referenced.Should().NotContain([
            "EricksonLopez.Concurrency",
            "EricksonLopez.Concurrency.Dapper",
            "EricksonLopez.Concurrency.Mediator",
            "EricksonLopez.Concurrency.Result",
            "EricksonLopez.Concurrency.Testing",
            "EricksonLopez.Concurrency.PostgreSql",
            "EricksonLopez.Concurrency.SqlServer",
            "EricksonLopez.Concurrency.MySql",
            "EricksonLopez.Concurrency.MariaDb",
            "EricksonLopez.Concurrency.Oracle",
            "EricksonLopez.Concurrency.Sqlite",
            "Dapper"
        ]);
    }

    [Fact]
    public void TestingPackage_ShouldOnlyDependOn_Abstractions()
    {
        string[] referenced = TestingAssembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToArray();
        referenced.Should().NotContain([
            "EricksonLopez.Concurrency",
            "EricksonLopez.Concurrency.Dapper",
            "EricksonLopez.Concurrency.AspNetCore",
            "EricksonLopez.Concurrency.Mediator",
            "EricksonLopez.Concurrency.Result",
            "EricksonLopez.Concurrency.PostgreSql",
            "EricksonLopez.Concurrency.SqlServer",
            "EricksonLopez.Concurrency.MySql",
            "EricksonLopez.Concurrency.MariaDb",
            "EricksonLopez.Concurrency.Oracle",
            "EricksonLopez.Concurrency.Sqlite",
            "Dapper"
        ]);
    }

    [Fact]
    public void MediatorIntegration_ShouldNotDependOn_DapperOrAspNetCoreOrDialectsOrResult()
    {
        string[] referenced = MediatorAssembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToArray();
        referenced.Should().NotContain([
            "EricksonLopez.Concurrency.Dapper",
            "EricksonLopez.Concurrency.AspNetCore",
            "EricksonLopez.Concurrency.Result",
            "EricksonLopez.Concurrency.Testing",
            "EricksonLopez.Concurrency.PostgreSql",
            "EricksonLopez.Concurrency.SqlServer",
            "EricksonLopez.Concurrency.MySql",
            "EricksonLopez.Concurrency.MariaDb",
            "EricksonLopez.Concurrency.Oracle",
            "EricksonLopez.Concurrency.Sqlite",
            "Dapper"
        ]);
    }

    [Fact]
    public void DialectAdapters_ShouldNotReference_CoreOrDapperOrSiblingDialects()
    {
        Assembly[] dialectAssemblies =
        [
            PostgreSqlAssembly,
            SqlServerAssembly,
            MySqlAssembly,
            MariaDbAssembly,
            OracleAssembly,
            SqliteAssembly
        ];

        string[] dialectNames = dialectAssemblies.Select(a => a.GetName().Name!).ToArray();

        foreach (Assembly asm in dialectAssemblies)
        {
            string selfName = asm.GetName().Name!;
            string[] referenced = asm.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToArray();

            referenced.Should().NotContain([
                "EricksonLopez.Concurrency",
                "EricksonLopez.Concurrency.Dapper",
                "EricksonLopez.Concurrency.AspNetCore",
                "EricksonLopez.Concurrency.Mediator",
                "EricksonLopez.Concurrency.Result",
                "EricksonLopez.Concurrency.Testing",
                "Dapper"
            ]);

            foreach (string sibling in dialectNames.Where(n => n != selfName))
            {
                referenced.Should().NotContain(sibling);
            }
        }
    }

    [Fact]
    public void AllAssemblies_ShouldHaveStandardEricksonLopezPrefixes()
    {
        AbstractionsAssembly.GetName().Name.Should().Be("EricksonLopez.Concurrency.Abstractions");
        CoreAssembly.GetName().Name.Should().Be("EricksonLopez.Concurrency");
        DapperAssembly.GetName().Name.Should().Be("EricksonLopez.Concurrency.Dapper");
        PostgreSqlAssembly.GetName().Name.Should().Be("EricksonLopez.Concurrency.PostgreSql");
        SqlServerAssembly.GetName().Name.Should().Be("EricksonLopez.Concurrency.SqlServer");
        MySqlAssembly.GetName().Name.Should().Be("EricksonLopez.Concurrency.MySql");
        MariaDbAssembly.GetName().Name.Should().Be("EricksonLopez.Concurrency.MariaDb");
        OracleAssembly.GetName().Name.Should().Be("EricksonLopez.Concurrency.Oracle");
        SqliteAssembly.GetName().Name.Should().Be("EricksonLopez.Concurrency.Sqlite");
        ResultAssembly.GetName().Name.Should().Be("EricksonLopez.Concurrency.Result");
        MediatorAssembly.GetName().Name.Should().Be("EricksonLopez.Concurrency.Mediator");
        TestingAssembly.GetName().Name.Should().Be("EricksonLopez.Concurrency.Testing");
        AspNetCoreAssembly.GetName().Name.Should().Be("EricksonLopez.Concurrency.AspNetCore");
    }

    [Fact]
    public void AllSourceAssemblies_MustNotContainObsoleteTypesOrMembers()
    {
        foreach (Assembly asm in AllSourceAssemblies)
        {
            var obsoleteTypes = asm.GetTypes()
                .Where(t => t.GetCustomAttribute<ObsoleteAttribute>() is not null)
                .Select(t => t.FullName)
                .ToList();

            obsoleteTypes.Should().BeEmpty($"Assembly {asm.GetName().Name} contains [Obsolete] types: {string.Join(", ", obsoleteTypes)}");

            var obsoleteMembers = asm.GetTypes()
                .SelectMany(t => t.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
                .Where(m => m.GetCustomAttribute<ObsoleteAttribute>() is not null)
                .Select(m => $"{m.DeclaringType?.Name}.{m.Name}")
                .ToList();

            obsoleteMembers.Should().BeEmpty($"Assembly {asm.GetName().Name} contains [Obsolete] members: {string.Join(", ", obsoleteMembers)}");
        }
    }

    [Fact]
    public void AllMarkdownDocFiles_MustUseKebabCaseNaming_UnlessReserved()
    {
        string solutionRoot = FindSolutionRoot();
        string[] reservedNames =
        [
            "README.md",
            "CHANGELOG.md",
            "CODE_OF_CONDUCT.md",
            "CONTRIBUTING.md",
            "SECURITY.md",
            "SUPPORT.md",
            "AUDIT.md",
            "LICENSE",
            "PULL_REQUEST_TEMPLATE.md"
        ];

        var mdFiles = Directory.GetFiles(solutionRoot, "*.md", SearchOption.AllDirectories)
            .Where(f =>
            {
                string normalized = f.Replace('\\', '/');
                return !normalized.Contains("/obj/") &&
                       !normalized.Contains("/bin/") &&
                       !normalized.Contains("/.git/") &&
                       !normalized.Contains("/node_modules/") &&
                       !normalized.Contains("/StrykerOutput/") &&
                       !normalized.Contains("/artifacts/") &&
                       !normalized.Contains("/BenchmarkDotNet.Artifacts/") &&
                       !normalized.Contains("/benchmarks/");
            })
            .Select(Path.GetFileName)
            .Where(name => !string.IsNullOrEmpty(name))
            .Where(name => !reservedNames.Contains(name, StringComparer.Ordinal))
            .Where(name => name!.Any(char.IsUpper) || name!.Contains('_', StringComparison.Ordinal))
            .ToList();

        mdFiles.Should().BeEmpty($"All non-reserved markdown files must use kebab-case: {string.Join(", ", mdFiles)}");
    }

    [Fact]
    public void AllProductionSourceFiles_MustSatisfyOneTypePerFile()
    {
        string solutionRoot = FindSolutionRoot();
        string srcPath = Path.Combine(solutionRoot, "src");

        var csFiles = Directory.GetFiles(srcPath, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) &&
                        !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar))
            .ToList();

        csFiles.Should().NotBeEmpty();

        var multiTypeFiles = new System.Collections.Generic.List<string>();
        foreach (string file in csFiles)
        {
            var lines = File.ReadAllLines(file)
                .Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal))
                .ToList();

            int topLevelTypes = 0;
            foreach (string line in lines)
            {
                string trimmed = line.Trim();
                if (System.Text.RegularExpressions.Regex.IsMatch(trimmed, @"^(public|internal|private|protected)?\s*(sealed|abstract|static|readonly)?\s*(class|struct|record|interface|enum)\s+[A-Za-z0-9_]+"))
                {
                    if (!line.StartsWith("        ", StringComparison.Ordinal) && !line.StartsWith("\t\t", StringComparison.Ordinal))
                    {
                        topLevelTypes++;
                    }
                }
            }

            if (topLevelTypes > 1)
            {
                multiTypeFiles.Add(Path.GetFileName(file));
            }
        }

        multiTypeFiles.Should().BeEmpty($"All production files in src/ must contain only one top-level type: {string.Join(", ", multiTypeFiles)}");
    }

    [Fact]
    public void AllCSharpSourceFiles_MustContainMitLicenseHeader()
    {
        string solutionRoot = FindSolutionRoot();
        string srcPath = Path.Combine(solutionRoot, "src");

        var csFiles = Directory.GetFiles(srcPath, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) &&
                        !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar))
            .ToList();

        csFiles.Should().NotBeEmpty();

        const string expectedHeader = "// Copyright © Erickson Lopez. MIT License.";
        var invalidFiles = csFiles
            .Where(f =>
            {
                string firstLine = File.ReadLines(f).FirstOrDefault() ?? string.Empty;
                return firstLine.Trim() != expectedHeader;
            })
            .Select(Path.GetFileName)
            .ToList();

        invalidFiles.Should().BeEmpty($"All source .cs files must have the standard MIT license header: {string.Join(", ", invalidFiles)}");
    }

    private static void AssertHasNoForbiddenDependencies(Assembly assembly, params string[] forbiddenDependencies)
    {
        var violations = new HashSet<string>(StringComparer.Ordinal);
        string assemblyName = assembly.GetName().Name ?? assembly.FullName ?? "UnknownAssembly";

        foreach (AssemblyName referencedAssembly in assembly.GetReferencedAssemblies())
        {
            if (MatchesForbiddenPrefix(referencedAssembly.Name, forbiddenDependencies))
            {
                violations.Add($"{assemblyName}->AssemblyReference:{referencedAssembly.Name}");
            }
        }

        InspectCustomAttributes(assembly.GetCustomAttributesData(), assemblyName, forbiddenDependencies, violations);

        const BindingFlags AllDeclared =
            BindingFlags.Public |
            BindingFlags.NonPublic |
            BindingFlags.Instance |
            BindingFlags.Static |
            BindingFlags.DeclaredOnly;

        foreach (Type type in assembly.GetTypes())
        {
            string ownerName = type.FullName ?? type.Name;
            InspectTypeDependency(type.BaseType, ownerName, forbiddenDependencies, violations);
            InspectCustomAttributes(type.GetCustomAttributesData(), ownerName, forbiddenDependencies, violations);

            if (type.IsGenericTypeDefinition)
            {
                foreach (Type genericParam in type.GetGenericArguments())
                {
                    foreach (Type constraint in genericParam.GetGenericParameterConstraints())
                    {
                        InspectTypeDependency(constraint, ownerName, forbiddenDependencies, violations);
                    }
                }
            }

            foreach (Type iface in type.GetInterfaces())
            {
                InspectTypeDependency(iface, ownerName, forbiddenDependencies, violations);
            }

            foreach (FieldInfo field in type.GetFields(AllDeclared))
            {
                InspectTypeDependency(field.FieldType, ownerName, forbiddenDependencies, violations);
                InspectCustomAttributes(field.GetCustomAttributesData(), ownerName, forbiddenDependencies, violations);
            }

            foreach (PropertyInfo prop in type.GetProperties(AllDeclared))
            {
                InspectTypeDependency(prop.PropertyType, ownerName, forbiddenDependencies, violations);
                InspectCustomAttributes(prop.GetCustomAttributesData(), ownerName, forbiddenDependencies, violations);
                foreach (ParameterInfo indexParam in prop.GetIndexParameters())
                {
                    InspectTypeDependency(indexParam.ParameterType, ownerName, forbiddenDependencies, violations);
                }
            }

            foreach (EventInfo evt in type.GetEvents(AllDeclared))
            {
                InspectTypeDependency(evt.EventHandlerType, ownerName, forbiddenDependencies, violations);
                InspectCustomAttributes(evt.GetCustomAttributesData(), ownerName, forbiddenDependencies, violations);
            }

            foreach (ConstructorInfo ctor in type.GetConstructors(AllDeclared))
            {
                InspectCustomAttributes(ctor.GetCustomAttributesData(), ownerName, forbiddenDependencies, violations);
                foreach (ParameterInfo param in ctor.GetParameters())
                {
                    InspectTypeDependency(param.ParameterType, ownerName, forbiddenDependencies, violations);
                    InspectCustomAttributes(param.GetCustomAttributesData(), ownerName, forbiddenDependencies, violations);
                }

                InspectMethodBody(ctor, ownerName, forbiddenDependencies, violations);
            }

            foreach (MethodInfo method in type.GetMethods(AllDeclared))
            {
                InspectTypeDependency(method.ReturnType, ownerName, forbiddenDependencies, violations);
                InspectCustomAttributes(method.GetCustomAttributesData(), ownerName, forbiddenDependencies, violations);
                InspectCustomAttributes(method.ReturnParameter.GetCustomAttributesData(), ownerName, forbiddenDependencies, violations);

                if (method.IsGenericMethodDefinition)
                {
                    foreach (Type genericParam in method.GetGenericArguments())
                    {
                        foreach (Type constraint in genericParam.GetGenericParameterConstraints())
                        {
                            InspectTypeDependency(constraint, ownerName, forbiddenDependencies, violations);
                        }
                    }
                }

                foreach (ParameterInfo param in method.GetParameters())
                {
                    InspectTypeDependency(param.ParameterType, ownerName, forbiddenDependencies, violations);
                    InspectCustomAttributes(param.GetCustomAttributesData(), ownerName, forbiddenDependencies, violations);
                }

                InspectMethodBody(method, ownerName, forbiddenDependencies, violations);
            }
        }

        violations.Should().BeEmpty(
            $"Assembly '{assemblyName}' must not depend on forbidden assemblies or namespaces: {string.Join(", ", violations)}");
    }

    private static void InspectMethodBody(
        MethodBase method,
        string ownerName,
        IReadOnlyList<string> forbiddenDependencies,
        HashSet<string> violations)
    {
        MethodBody? body = method.GetMethodBody();
        if (body is null)
        {
            return;
        }

        foreach (LocalVariableInfo local in body.LocalVariables)
        {
            InspectTypeDependency(local.LocalType, ownerName, forbiddenDependencies, violations);
        }

        foreach (ExceptionHandlingClause clause in body.ExceptionHandlingClauses)
        {
            if (clause.Flags == ExceptionHandlingClauseOptions.Clause)
            {
                InspectTypeDependency(clause.CatchType, ownerName, forbiddenDependencies, violations);
            }
        }
    }

    private static void InspectCustomAttributes(
        IList<CustomAttributeData> attributes,
        string ownerName,
        IReadOnlyList<string> forbiddenDependencies,
        HashSet<string> violations)
    {
        foreach (CustomAttributeData attr in attributes)
        {
            InspectTypeDependency(attr.AttributeType, ownerName, forbiddenDependencies, violations);
            foreach (CustomAttributeTypedArgument arg in attr.ConstructorArguments)
            {
                InspectTypedArgument(arg, ownerName, forbiddenDependencies, violations);
            }

            foreach (CustomAttributeNamedArgument namedArg in attr.NamedArguments)
            {
                InspectTypedArgument(namedArg.TypedValue, ownerName, forbiddenDependencies, violations);
            }
        }
    }

    private static void InspectTypedArgument(
        CustomAttributeTypedArgument argument,
        string ownerName,
        IReadOnlyList<string> forbiddenDependencies,
        HashSet<string> violations)
    {
        InspectTypeDependency(argument.ArgumentType, ownerName, forbiddenDependencies, violations);
        if (argument.Value is Type typeValue)
        {
            InspectTypeDependency(typeValue, ownerName, forbiddenDependencies, violations);
        }
        else if (argument.Value is IReadOnlyCollection<CustomAttributeTypedArgument> nestedArgs)
        {
            foreach (CustomAttributeTypedArgument nested in nestedArgs)
            {
                InspectTypedArgument(nested, ownerName, forbiddenDependencies, violations);
            }
        }
    }

    private static void InspectTypeDependency(
        Type? dependencyType,
        string ownerName,
        IReadOnlyList<string> forbiddenDependencies,
        HashSet<string> violations)
    {
        if (dependencyType is null || dependencyType.IsGenericParameter)
        {
            return;
        }

        while (dependencyType.HasElementType)
        {
            dependencyType = dependencyType.GetElementType()!;
            if (dependencyType.IsGenericParameter)
            {
                return;
            }
        }

        if (dependencyType.IsGenericType)
        {
            foreach (Type arg in dependencyType.GetGenericArguments())
            {
                InspectTypeDependency(arg, ownerName, forbiddenDependencies, violations);
            }
        }

        if (MatchesForbiddenPrefix(dependencyType.Namespace, forbiddenDependencies) ||
            MatchesForbiddenPrefix(dependencyType.Assembly.GetName().Name, forbiddenDependencies))
        {
            violations.Add($"{ownerName}->{dependencyType.FullName}");
        }
    }

    private static bool MatchesForbiddenPrefix(string? candidate, IReadOnlyList<string> forbiddenDependencies)
    {
        if (string.IsNullOrEmpty(candidate))
        {
            return false;
        }

        for (int i = 0; i < forbiddenDependencies.Count; i++)
        {
            string forbidden = forbiddenDependencies[i];
            if (candidate.Equals(forbidden, StringComparison.OrdinalIgnoreCase) ||
                candidate.StartsWith(forbidden + ".", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static string FindSolutionRoot()
    {
        string dir = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(dir))
        {
            if (File.Exists(Path.Combine(dir, "EricksonLopez.Concurrency.slnx")) ||
                File.Exists(Path.Combine(dir, "Directory.Packages.props")))
            {
                return dir;
            }

            dir = Directory.GetParent(dir)?.FullName ?? string.Empty;
        }

        return AppDomain.CurrentDomain.BaseDirectory;
    }
}
