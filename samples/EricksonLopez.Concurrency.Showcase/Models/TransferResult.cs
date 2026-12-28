// Copyright © Erickson Lopez. MIT License.

namespace EricksonLopez.Concurrency.Showcase.Models;

public sealed record TransferResult(string TransactionId, string SourceAccountId, string TargetAccountId, decimal Amount, long NewVersion);
