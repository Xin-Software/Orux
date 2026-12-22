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


def check_brain(page):
    """Share one corrected preference across independent conversations."""
    page.get_by_role("link", name="Brain", exact=True).click()
    # This fixture uses the earlier automatic recall behaviour.
    page.evaluate(r"""async () => {
        const base = location.pathname.replace(/\/brain$/, "");
        const result = await fetch(base + "/editor/brain-setup", {
            method: "POST",
            headers: {"Content-Type": "application/json",
                      "X-CSRF-Token": document.querySelector("meta[name=csrf-token]").content},
            body: JSON.stringify({identity: "Atlas", instructions: "Coordinate incident reviews.",
                                  model: "default", template: "sequential"})
        });
        if (!result.ok) throw Error(await result.text());
    }""")
    page.reload()
    message = page.get_by_label("Message", exact=True)
    history = page.get_by_role("log")

    def send(text):
        message.fill(text)
        page.get_by_role("button", name="Send", exact=True).click()
        expect(history).to_contain_text("handled", timeout=15000)

    def ask():
        page.get_by_role("link", name="New conversation").click()
        expect(history).to_be_empty()
        send("Write an incident report.")

    page.get_by_label("Remember this message").check()
    # Drop the first acknowledgement after the server accepted the message.
    def lose_receipt(route):
        assert route.fetch().ok
        route.abort()

    page.route("**/editor/brain-send", lose_receipt, times=1)
    message.fill("Use UTC for incident reports.")
    page.get_by_role("button", name="Send", exact=True).click()
    expect(page.locator("#brain > [role=alert]")).to_be_visible()
    send("Use UTC for incident reports.")
    expect(history.locator("article")).to_have_count(1)
    expect(page.get_by_role("navigation", name="Recent conversations").get_by_role("link")).to_have_count(1)
    ask()
    expect(history).to_contain_text("UTC")
    expect(history.get_by_role("link", name="Memory source · revision 1")).to_be_visible()
    page.get_by_role("button", name="Operator memory").click()
    dialog = page.get_by_role("dialog", name="Operator memory")
    dialog.get_by_role("button", name="Edit").click()
    dialog.get_by_label("Memory text").fill("Use local time for incident reports.")
    dialog.get_by_role("button", name="Save memory").click()
    expect(dialog.get_by_text("Use local time for incident reports.")).to_be_visible()
    dialog.get_by_role("button", name="Close").click()
    ask()
    expect(history).to_contain_text("local time")
    expect(history).not_to_contain_text("UTC")
    expect(history.get_by_role("link", name="Memory source · revision 2")).to_be_visible()
    page.get_by_role("button", name="Operator memory").click()
    dialog.get_by_role("button", name="Forget").click()
    expect(dialog.get_by_text("No matching memories.")).to_be_visible()
    dialog.get_by_role("button", name="Close").click()
    ask()
    expect(history).not_to_contain_text("local time")
    expect(history).not_to_contain_text("Memory source")
    page.get_by_role("link", name="Use UTC for incident reports.").click()
    expect(history).to_contain_text("Use UTC")
    controls = page.get_by_text("Workflow and recovery", exact=False)
    controls.click()
    page.get_by_role("button", name="Review published version").click()
    expect(controls.locator("..")).not_to_have_attribute("open", "")
    controls.click()
    page.get_by_role("button", name="Disable brain").click()
    expect(message).to_be_hidden()
    controls.click()
    page.get_by_role("button", name="Restore default").click()
    expect(message).to_be_enabled()
