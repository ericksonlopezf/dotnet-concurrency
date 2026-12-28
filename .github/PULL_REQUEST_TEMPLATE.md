## Description

Please include a summary of the change and which issue is fixed (if any).
Include relevant motivation and context.

## Affected Packages
Please check all packages that are affected by this PR:
- [ ] `EricksonLopez.Concurrency` (Core)
- [ ] `EricksonLopez.Concurrency.Abstractions`
- [ ] `EricksonLopez.Concurrency.AspNetCore`
- [ ] `EricksonLopez.Concurrency.Dapper`
- [ ] `EricksonLopez.Concurrency.MariaDb`
- [ ] `EricksonLopez.Concurrency.Mediator`
- [ ] `EricksonLopez.Concurrency.MySql`
- [ ] `EricksonLopez.Concurrency.Oracle`
- [ ] `EricksonLopez.Concurrency.PostgreSql`
- [ ] `EricksonLopez.Concurrency.Result`
- [ ] `EricksonLopez.Concurrency.Sqlite`
- [ ] `EricksonLopez.Concurrency.SqlServer`
- [ ] `EricksonLopez.Concurrency.Testing`

## Checklist

Before submitting this PR, please verify the following:
- [ ] I have performed a self-review of my own code.
- [ ] I have updated the `CHANGELOG.md` (if applicable).
- [ ] I have added/updated unit tests or integration tests.
- [ ] Local build passes (`dotnet build EricksonLopez.Concurrency.slnx -c Release`) with 0 warnings (`TreatWarningsAsErrors=true`, `CS1591 = 0`).
- [ ] Local tests pass (`dotnet test EricksonLopez.Concurrency.slnx -c Release`) with Roy Osherove naming (`Method_Scenario_Result`).
- [ ] Showcase runs successfully (`dotnet run --project samples/EricksonLopez.Concurrency.Showcase -- --all`).
- [ ] `<ImplicitUsings>disable</ImplicitUsings>` and exact `Count == 1` top-level type per `.cs` file preserved in `src/`.
- [ ] I verified compliance using `pwsh -File ./scripts/verify-compliance.ps1`.
- [ ] Stryker mutation testing maintains the **>= 95%** break threshold (`stryker-*-config.json`).
- [ ] Benchmarks confirmed no regressions (<= 5% latency regression vs baseline, 0 B on zero-alloc paths).
