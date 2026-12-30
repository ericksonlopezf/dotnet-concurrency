# Native AOT & Trimming Compatibility

**Author:** Erickson Lopez ([ericksonlopezf@gmail.com](mailto:ericksonlopezf@gmail.com))  
**License:** MIT License  

---

## 1. Native AOT & Trimming Mandate

`EricksonLopez.Concurrency` is architected for **Native AOT compatibility** on .NET 10 (`12/13` packages are Full Native AOT compatible, while `EricksonLopez.Concurrency.Dapper` is `Partial` AOT due to `Dapper 2.1.100` runtime `Reflection.Emit`).

The following properties are configured in `Directory.Build.props` and apply to all source projects:

```xml
<PropertyGroup>
  <!-- Native AOT trim-safe annotation enforcement -->
  <IsAotCompatible>true</IsAotCompatible>
  <EnableTrimAnalyzer>true</EnableTrimAnalyzer>
  <!-- Zero-tolerance for compiler warnings (includes trim and AOT warnings) -->
  <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
</PropertyGroup>
```

> **Note**: `<EnableSingleFileAnalyzer>` is not configured in `Directory.Build.props`. Single-file publish compatibility is validated indirectly by the Native AOT trim analysis, which is a strict superset of single-file requirements.

---

## 2. Zero Reflection & Package-Level Native AOT Matrix

- `ConcurrencyVersion`, `ExpectedVersion`, `ActualVersion`, `ConcurrencyToken`, `XminConcurrencyToken`, and `OracleRowScnToken` are `readonly record struct` value types (`SqlServerRowVersionToken` is a `readonly struct` backed by a defensive `byte[]` copy and uppercase hex string).
- `EricksonLopez.Concurrency.AspNetCore` includes a source-generated `ConcurrencyProblemDetailsJsonContext` (`[JsonSerializable(typeof(ConcurrencyProblemDetails))]`) registered automatically by `AddConcurrencyAspNetCore()` and used directly by `ConcurrencyConflictMiddleware` and `ConcurrencyConflictHttpResult`.
- `EricksonLopez.Concurrency.Mediator` implements `ConcurrencyBehavior<TRequest, TResponse>` as a `sealed class` over `where TNext : struct, INext<TResponse>`. Under `PublishAot=true`, when `TResponse` is a value type such as `EricksonLopez.Result.Result<T>`, register the closed-generic overload `services.AddConcurrencyMediatorBehavior<TCommand, Result<TDto>>()` so the AOT compiler statically generates the native generic specialization.
- **Third-Party Limitation (`EricksonLopez.Concurrency.Dapper`)**: `Dapper 2.1.x` relies on runtime `System.Reflection.Emit.DynamicMethod` and `Type.MakeGenericType` inside `SqlMapper`, which is incompatible with `PublishAot=true`. All other **12 packages** in the ecosystem compile and execute cleanly as a self-contained Native AOT binary in `EricksonLopez.Concurrency.AotSmokeTest`.

---

## 3. Native AOT Test Suite (`EricksonLopez.Concurrency.AotSmokeTest`)

The dedicated Native AOT test suite is located in `tests/EricksonLopez.Concurrency.AotSmokeTest`:

```xml
<PropertyGroup>
  <OutputType>Exe</OutputType>
  <TargetFramework>net10.0</TargetFramework>
  <PublishAot>true</PublishAot>
  <EnableTrimAnalyzer>true</EnableTrimAnalyzer>
  <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
</PropertyGroup>
```

### Why a Standalone Executable Project?

1. **Test Runner Reflection Isolation**: Standard test harnesses (xUnit, Moq, AwesomeAssertions) depend on runtime reflection and dynamic IL generation for test discovery, which are fundamentally incompatible with full Native AOT trimming (`PublishAot=true`).
2. **True Compilation & Trimming Verification**: A standalone executable project compiles directly with `PublishAot=true` and exercises the library's real public APIs, CAS controllers, dialect tokens, conflict resolvers, diagnostics, and result mappings directly as native machine code.

### Running the Native AOT Smoke Test

```bash
# Run directly (via dotnet run, no native compilation)
dotnet run --project tests/EricksonLopez.Concurrency.AotSmokeTest/EricksonLopez.Concurrency.AotSmokeTest.csproj

# Publish as a self-contained Linux native binary (as in CI)
dotnet publish tests/EricksonLopez.Concurrency.AotSmokeTest/EricksonLopez.Concurrency.AotSmokeTest.csproj \
  -c Release -r linux-x64 --self-contained -o ./aot-output

./aot-output/EricksonLopez.Concurrency.AotSmokeTest
```

### CI Integration

The smoke test is run automatically as part of the CI pipeline (`aot-smoke-test.yml`) after every successful build and test pass on `main` and `develop` branches. See [docs/ci-cd.md](ci-cd.md) for the full pipeline description.
