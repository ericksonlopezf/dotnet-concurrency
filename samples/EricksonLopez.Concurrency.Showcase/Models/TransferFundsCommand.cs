// Copyright © Erickson Lopez. MIT License.
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.Mediator;
using EricksonLopez.Mediator;
using EricksonLopez.Result;

namespace EricksonLopez.Concurrency.Showcase.Models;

public sealed record TransferFundsCommand(
    string SourceAccountId,
    string TargetAccountId,
    decimal Amount,
    ExpectedVersion? ExpectedVersion = null,
    IConcurrencyToken? ConcurrencyToken = null) : IConcurrencyAwareRequest<Result<TransferResult>>, IRequest<Result<TransferResult>>;
