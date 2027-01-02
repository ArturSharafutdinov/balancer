using Balancer.Core.Commands;
using Balancer.Core.Messages;
using Balancer.Core.Rules;
using Balancer.Data;
using Microsoft.Data.Sqlite;

namespace Balancer.Agent.Enforcement;

/// <summary>Restores a backup. Its rules go the same way as rules that the user has changed, so looser ones wait for 24 hours.</summary>
internal sealed class BackupKeeper(SqliteConnection database, string folder, RuleEnforcer enforcer, Func<DateTimeOffset> now)
{
    public AgentReply Execute(AgentRequest request)
    {
        if (request.Path is not { } path || BackupFile.Read(path) is not { IsSupported: true })
        {
            return new AgentReply("The file is not a backup.");
        }

        // The copy can be brought to the current version of the tables, and the file of the user stays as it is.
        string copy = Path.Combine(folder, "restore.tmp");
        try
        {
            File.Copy(path, copy, overwrite: true);
            File.SetAttributes(copy, FileAttributes.Normal);
            RuleSet? rules;
            IReadOnlyList<MessageList> messages;
            using (SqliteConnection backup = Database.OpenForWriting(copy))
            {
                (rules, messages) = BackupFile.ReadContent(backup, now());
            }

            if (rules is not null && enforcer.Restore(rules) is { Problem: not null } refused)
            {
                return refused;
            }

            BackupFile.AddTo(database, copy, messages, now());
            // The time played in the added sessions counts for the limits.
            enforcer.Update();
            return new AgentReply();
        }
        finally
        {
            File.Delete(copy);
        }
    }
}
