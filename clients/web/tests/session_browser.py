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
