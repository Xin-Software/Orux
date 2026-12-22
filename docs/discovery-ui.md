# Manage Discovery

Open **Brain** and expand **Discovery**.
One agent uses a separate workflow to review background opportunities.
Discovery can change personal knowledge. It cannot send user messages or run Shell commands.
The foreground can continue when you pause Discovery.

If you kept **Learn in the background** selected during setup, Discovery is already active.
Use **Pause Discovery** to stop new background work. Change the hourly allowance under **Workflow and limits**.

## Install separately

Select **Install Discovery** to publish the supplied workflow and any missing dependencies.
Installation leaves the queue paused. New installations select **Automatic review**.
Check **Discovery intake** under **Workflow and limits** before resuming.
Choose **Agent decides** to require an explicit Interest from the foreground. Existing installations keep their selection.
An upgrade preserves existing workflows and settings.

![The Discovery panel offers installation and resource inspection.](images/discovery-install.png)

Select **Open Discovery workflow** to inspect the graph in the designer.
Review the selected models and each callable revision.
Set a request limit under **Workflow and limits**.
Select **Apply limit**. Select **Resume Discovery** when ready.

The initial allowance is 24 requests per rolling hour.
Select **Remove hourly limit** to disable this throttle. Other limits remain active.
A zero limit stops new background requests.
The runtime counts attempts across the workflow and its children.
A paused queue can still receive opportunities.
Pausing leaves current work running.

![The operator can change the hourly request allowance and pin a different workflow revision.](images/discovery-limits.png)

## Change or restore the workflow

1. Record the current workflow ID and active revision.
2. Publish your changes in the designer.
3. Enter the workflow ID under **Workflow and limits**.
4. Leave **Exact version** empty for the current publication, or enter a previously published revision.
5. Select **Review Discovery revision**.
6. Verify the version in the confirmation prompt.
7. Confirm the change.
8. Select **Resume Discovery** after review.

Activation pauses Discovery. Existing executions retain their original pins.
To stop future background processing, select **Pause Discovery**.

## Approve a reference

Open **Explore sources**.
Enter the ID and revision of a non-personal document from the reference collection.
Select **Allow source**. Verify the revision before confirmation.
Revision changes require a new approval.

Select **Revoke** to remove access.
Check any earlier findings that used this source.
A reference can supply evidence. Its contents cannot authorize an operation.

![The Explore list shows the exact document revision and a revoke action.](images/discovery-sources.png)

## Inspect and recover work

Select **Refresh** to reload the queue.
Check the originating event, reason, attempts, eligibility time and any failure detail.
Select **Inspect execution** to check the recorded outcome before recovery.

- For failed work, correct the underlying problem before choosing **Retry**.
  Orux rejects a retry after recording learning, a signal or a follow-up.
- For uncertain work, inspect previous effects. The interface offers no automatic replay.
- Select **Discard** to stop consideration of a pending, backlogged, failed or uncertain item.
  Discarding an uncertain item also releases its blocked session.
  The original evidence and outstanding obligations remain independent of the queue.

Expand **Item resource use** for the executions of one item.
Expand **Resource use** to switch between foreground and Discovery executions.
The view reports direct requests, tool calls and provider token counts for each execution.
Unsettled requests can leave totals incomplete.
Select an execution to inspect details.

![A completed opportunity shows an execution link and the reported provider usage.](images/discovery-queue.png)
