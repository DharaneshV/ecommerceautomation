"""Exercise the catalog UI against the disposable database in the SQL Server job."""
import os
import secrets
from playwright.sync_api import expect, sync_playwright

with sync_playwright() as playwright:
    browser = playwright.chromium.launch(executable_path=os.environ["CHROME_BIN"])
    page = browser.new_page()
    origin = "http://127.0.0.1:4200"
    customer_password = secrets.token_urlsafe(30)
    page.goto(origin + "/categories")
    expect(page).to_have_url(origin + "/login")
    page.get_by_role("link", name="Create an account").click()
    page.get_by_label("Email").fill("customer@example.test")
    page.get_by_label("Password").fill(customer_password)
    page.get_by_role("button", name="Create account").click()
    expect(page.get_by_role("status")).to_contain_text("Account created")

    def sign_in(email, password):
        expect(page.get_by_role("heading", name="Sign in")).to_be_visible()
        page.get_by_label("Email").fill(email)
        page.get_by_label("Password").fill(password)
        page.get_by_role("button", name="Sign in").click()

    sign_in("customer@example.test", customer_password)
    expect(page.get_by_role("heading", name="Shop products")).to_be_visible()
    expect(page.get_by_role("link", name="Categories")).to_have_count(0)
    page.goto(origin + "/categories")
    expect(page).to_have_url(origin + "/shop")
    page.get_by_role("button", name="Sign out").click()
    sign_in("admin@example.test", os.environ["TEST_ADMIN_PASSWORD"])
    expect(page).to_have_url(origin + "/products")
    page.get_by_role("link", name="Categories").click()
    expect(page.get_by_role("heading", name="Categories", exact=True)).to_be_visible()

    def row(name):
        return page.get_by_role("listitem").filter(has_text=name)

    def click(name):
        page.get_by_role("button", name=name, exact=True).click()

    def delete(name):
        row(name).get_by_role("button", name="Delete").click()
        click("Confirm delete")

    page.get_by_label("Name", exact=True).fill("Stationery")
    click("Create category")
    expect(row("Stationery")).to_have_count(1)
    page.get_by_label("Name", exact=True).fill("Stationery")
    click("Create category")
    expect(page.get_by_role("alert")).to_contain_text("already in use")
    row("Stationery").get_by_role("button", name="Edit").click()
    page.get_by_label("Name", exact=True).fill("Office supplies")
    click("Save category")
    expect(row("Office supplies")).to_have_count(1)
    page.get_by_role("link", name="Products").click()
    expect(page.get_by_role("heading", name="Products", exact=True)).to_be_visible()
    page.get_by_label("Name", exact=True).fill("Notebook")
    page.get_by_label("Category", exact=True).select_option(label="Office supplies")
    page.get_by_label("Price").fill("-1")
    expect(page.get_by_role("button", name="Create product")).to_be_disabled()
    page.get_by_label("Price").fill("4.75")
    click("Create product")
    expect(row("Notebook")).to_contain_text("Office supplies")
    row("Notebook").get_by_role("button", name="Edit").click()
    page.get_by_label("Price").fill("5.25")
    click("Save product")
    expect(row("Notebook")).to_contain_text("5.25")
    page.reload()
    expect(row("Notebook")).to_contain_text("5.25")
    page.get_by_role("link", name="Categories").click()
    expect(page.get_by_role("heading", name="Categories", exact=True)).to_be_visible()
    delete("Office supplies")
    expect(page.get_by_role("alert")).to_contain_text("still has products")
    page.get_by_role("link", name="Products").click()
    expect(page.get_by_role("heading", name="Products", exact=True)).to_be_visible()
    delete("Notebook")
    expect(row("Notebook")).to_have_count(0)
    page.get_by_role("link", name="Categories").click()
    expect(page.get_by_role("heading", name="Categories", exact=True)).to_be_visible()
    expect(row("Office supplies")).to_have_count(1)
    delete("Office supplies")
    expect(row("Office supplies")).to_have_count(0)
    browser.close()
    print("Catalog create, edit, list, delete, validation and restricted deletion passed.")
