using FluentMigrator;

namespace Orux.Hosting;

/// <summary>Adds an indexed lookup for Elsa parent workflow instances.</summary>
/// <remarks>Elsa Dapper 3.11 stores the parent identifier in WorkflowState.</remarks>
[Migration(100001, "Orux: indexed Elsa parent workflow lookup")]
public sealed class WorkflowParentIndex : Migration
{
    /// <inheritdoc/>
    public override void Up()
    {
        Execute.Sql(
            """
            ALTER TABLE WorkflowInstances ADD COLUMN ParentWorkflowInstanceId TEXT
                GENERATED ALWAYS AS (json_extract(WorkflowState, '$.parentWorkflowInstanceId'))
                VIRTUAL;
            CREATE INDEX IX_Orux_WorkflowInstances_Parent
                ON WorkflowInstances(ParentWorkflowInstanceId);
            """
        );
    }

    /// <inheritdoc/>
    public override void Down()
    {
        Execute.Sql(
            """
            DROP INDEX IX_Orux_WorkflowInstances_Parent;
            ALTER TABLE WorkflowInstances DROP COLUMN ParentWorkflowInstanceId;
            """
        );
    }
}
