// Copyright © Erickson Lopez. MIT License.
using EricksonLopez.Concurrency.Abstractions;

namespace EricksonLopez.Concurrency.Showcase.Models;

public sealed class BankAccount : IVersionedEntity<BankAccount>, IMutableVersionedEntity
{
    public string AccountId { get; init; } = string.Empty;

    public string Owner { get; set; } = string.Empty;

    public decimal Balance { get; set; }

    public long Version { get; set; }

    public ConcurrencyVersion<BankAccount> TypedVersion => new(Version);

    public BankAccount()
    {
    }

    public BankAccount(string accountId, string owner, decimal balance, long version)
    {
        AccountId = accountId;
        Owner = owner;
        Balance = balance;
        Version = version;
    }
}
