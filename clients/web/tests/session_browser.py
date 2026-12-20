"""Session setup through the web client."""


from playwright.sync_api import expect


def create_session(page, workflow):
    page.get_by_role("link", name="Sessions", exact=True).click()
    page.get_by_role("button", name="New Session", exact=True).click()
    wizard = page.get_by_role("dialog")
    expect(wizard.get_by_label("Published workflow")).to_be_hidden()
    wizard.get_by_role("button", name="Continue").click()
    expect(wizard.get_by_text("Choose an environment", exact=True)).to_be_hidden()
    wizard.get_by_label("Published workflow").select_option(workflow)
    wizard.get_by_role("button", name="Create session").click()


def check_memory(page, workflow):
    """A saved preference stays under operator control across two sessions."""
    page.get_by_role("button", name="Remember this input").last.click()
    dialog = page.get_by_role("dialog", name="Operator memory")
    note = dialog.get_by_label("Memory text", exact=True)
    note.fill("Use UTC for incident reports.")
    dialog.get_by_role("button", name="Save memory").click()
    expect(dialog.get_by_text("Use UTC for incident reports.")).to_be_visible()
    dialog.get_by_role("button", name="Close").click()
    create_session(page, workflow)
    page.get_by_role("button", name="Operator memory").click()
    search = dialog.get_by_label("Search memories")
    search.fill("incident")
    search.press("Enter")
    expect(dialog.get_by_role("link", name="Source execution")).to_be_visible()
    other = page.context.new_page()
    other.goto(page.url)
    other.get_by_role("button", name="Operator memory").click()
    stale = other.get_by_role("dialog", name="Operator memory")
    expect(stale.get_by_text("Use UTC for incident reports.")).to_be_visible()
    dialog.get_by_role("button", name="Edit").click()
    note.fill("Use local time for incident reports.")
    dialog.get_by_role("button", name="Save memory").click()
    expect(dialog.get_by_text("Use local time for incident reports.")).to_be_visible()
    stale.get_by_role("button", name="Insert into message").click()
    expect(stale.get_by_role("alert")).to_contain_text("This memory changed")
    expect(other.locator(".session-submit .compact-field")).to_have_value("")
    other.close()
    answer = page.get_by_label("Answer", exact=True)
    expect(answer).to_have_value("")
    dialog.get_by_role("button", name="Insert into message").click()
    expect(answer).to_have_value("Use local time for incident reports.")
    expect(page.locator(".session-submit [name=typedValue]")).to_have_value(
        '"Use local time for incident reports."'
    )
    expect(page.locator(".turn")).to_have_count(0)
    page.get_by_role("button", name="Operator memory").click()
    dialog.get_by_role("button", name="Forget").click()
    expect(dialog.get_by_text("No matching memories.")).to_be_visible()
    dialog.get_by_role("button", name="Close").click()
