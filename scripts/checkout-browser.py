"""Verify checkout using synthetic accounts on the disposable CI server."""
import json
from pathlib import Path
import os
import secrets
from concurrent.futures import ThreadPoolExecutor
from threading import Barrier
from urllib.error import HTTPError
from urllib.request import Request, urlopen

from playwright.sync_api import expect, sync_playwright

origin = "http://127.0.0.1:4200"
api = "http://127.0.0.1:5070/api"


def request(path, token=None, method="GET", body=None):
    headers = {"Content-Type": "application/json"}
    if token:
        headers["Authorization"] = "Bearer " + token
    req = Request(api + path, headers=headers, method=method,
                  data=json.dumps(body).encode() if body is not None else None)
    try:
        with urlopen(req, timeout=30) as response:
            data = response.read()
            return response.status, json.loads(data) if data else None
    except HTTPError as error:
        return error.code, None


def customer(email):
    credentials = {"email": email, "password": secrets.token_urlsafe(32)}
    assert request("/auth/register", method="POST", body=credentials)[0] == 201
    return credentials, request("/auth/login", method="POST", body=credentials)[1]["accessToken"]


def product(name):
    return next(p for p in request("/products")[1] if p["name"] == name)


captures = Path("demo-captures")
captures.mkdir(exist_ok=True)
credentials, token = customer("checkout@example.test")
item = product("Pocket notebook")
assert item["stock"] == 3
with sync_playwright() as browser_api:
    browser = browser_api.chromium.launch(executable_path=os.environ["CHROME_BIN"])
    page = browser.new_page()
    page.goto(origin + "/login")
    page.get_by_label("Email").fill(credentials["email"])
    page.get_by_label("Password").fill(credentials["password"])
    page.get_by_role("button", name="Sign in").click()
    page.get_by_role("heading", name="Shop products").wait_for()
    page.get_by_label("Keyword").fill(item["name"])
    page.get_by_role("button", name="Search").click()
    page.get_by_role("link", name=item["name"]).click()
    page.get_by_role("button", name="Add to cart").click()
    expect(page.get_by_role("status")).to_have_text("Added to cart.")
    page.get_by_role("link", name="View cart").click()
    page.get_by_role("link", name="Checkout").click()
    page.get_by_role("button", name="Place order").click()
    expect(page.get_by_role("alert")).to_contain_text("delivery address")
    page.get_by_label("Delivery address").fill("10 Market Street")
    page.get_by_label("Payment simulation").select_option("decline")
    page.get_by_role("button", name="Place order").click()
    expect(page.get_by_role("alert")).to_contain_text("declined")
    assert product(item["name"])["stock"] == 3
    assert request("/cart", token)[1]["total"] == 3.25
    assert request("/orders", token)[1] == []
    page.get_by_label("Payment simulation").select_option("approve")
    page.get_by_role("button", name="Place order").click()
    expect(page.get_by_text("Order confirmed.")).to_be_visible()
    page.screenshot(path=captures / "customer-confirmation.png")
    assert product(item["name"])["stock"] == 2
    assert request("/cart", token)[1]["items"] == []
    admin = request("/auth/login", method="POST", body={
        "email": "admin@example.test", "password": os.environ["TEST_ADMIN_PASSWORD"]})[1]["accessToken"]
    assert request("/products/" + str(item["id"]), admin, "PUT", {**item, "price": 8})[0] == 200
    assert product(item["name"])["price"] == 8
    page.get_by_role("link", name="Order history", exact=True).click()
    page.get_by_role("link", name="Order #").click()
    expect(page.get_by_role("listitem")).to_contain_text("at 3.25")
    expect(page.get_by_text("Total 3.25", exact=True)).to_be_visible()
    # Exercise a transient read failure in the rendered storefront; checkout has already succeeded.
    page.set_viewport_size({"width": 360, "height": 780})
    history_reads = []
    def unavailable_once(route):
        history_reads.append(route.request.method)
        route.fulfill(status=503, content_type="application/problem+json",
                      body=json.dumps({"status":503, "requestId":"browser-fixture"}))
    page.route("**/api/orders", unavailable_once, times=1)
    page.get_by_role("link", name="Order history", exact=True).click()
    expect(page.get_by_role("alert")).to_contain_text("browser-fixture")
    retry = page.get_by_role("button", name="Retry order history")
    retry.focus()
    expect(retry).to_be_focused()
    with page.expect_request(lambda r: r.url.endswith("/api/orders") and r.method == "GET"):
        retry.press("Enter")
    page.get_by_role("link", name="Order #").wait_for()
    assert history_reads == ["GET"]
    assert page.evaluate("document.documentElement.scrollWidth <= window.innerWidth")
    assert len(request("/orders", token)[1]) == 1
    page.get_by_role("link", name="Order #").click()
    order_id = request("/orders", token)[1][0]["id"]
    page.get_by_role("button", name="Cancel order").click()
    expect(page.get_by_text("Payment: Reversed")).to_be_visible()
    expect(page.get_by_text("Order status: Cancelled")).to_be_visible()
    assert request(f"/orders/{order_id}/cancel", token, "POST", {})[0] == 409
    assert product(item["name"])["stock"] == 3
    browser.close()

last = product("Checkout race fixture")
tokens = [customer(f"race-{i}@example.test")[1] for i in range(2)]
for bearer in tokens:
    assert request(f"/cart/items/{last['id']}", bearer, "POST", {"quantity": 1})[0] == 200
gate = Barrier(2)


def compete(bearer):
    gate.wait(timeout=10)
    return request("/orders", bearer, "POST", {"deliveryAddress": "22 Test Street", "simulation": "approve"})[0]


with ThreadPoolExecutor(max_workers=2) as pool:
    results = list(pool.map(compete, tokens))
assert sorted(results) == [201, 409], results
assert product(last["name"])["stock"] == 0
for bearer, status in zip(tokens, results):
    assert len(request("/cart", bearer)[1]["items"]) == (0 if status == 201 else 1)
    assert len(request("/orders", bearer)[1]) == (1 if status == 201 else 0)
print("Checkout, decline rollback, price snapshot and cancellation verified. Last-unit race returned 201 and 409.")

# At this point the fixtures contain one cancelled notebook order and one paid
# last-unit order for 1.00. Verify the dashboard before adding another customer.
report = request("/admin/dashboard", admin)[1]
assert (report["sales"], report["orders"], report["products"], report["customers"]) == (1, 2, 16, 4)
assert {s["status"]: s["count"] for s in report["statuses"]} == {"Cancelled": 1, "Placed": 1}
assert report["productsSold"] == [{"productId": last["id"], "name": last["name"], "units": 1, "sales": 1}]
stock_path = f"/admin/inventory/{item['id']}"
with sync_playwright() as browser_api:
    browser = browser_api.chromium.launch(executable_path=os.environ["CHROME_BIN"])
    page = browser.new_page()
    page.goto(origin + "/login")
    page.get_by_label("Email").fill("admin@example.test")
    page.get_by_label("Password").fill(os.environ["TEST_ADMIN_PASSWORD"])
    page.get_by_role("button", name="Sign in").click()
    page.get_by_role("link", name="Inventory").click()
    row = page.locator("section").filter(has=page.get_by_role("heading", name=item["name"], exact=True))
    expect(row).to_contain_text("Available: 3")
    row.get_by_label("Reorder level").fill("1")
    row.get_by_role("button", name="Save reorder level").click()
    expect(row).to_contain_text("Reorder level: 1")
    row.get_by_label("Stock adjustment").fill("-2")
    row.get_by_role("button", name="Apply adjustment").click()
    expect(row).to_contain_text("Available: 1 · Low")
    row.get_by_label("Stock adjustment").fill("-2")
    row.get_by_role("button", name="Apply adjustment").click()
    expect(page.get_by_role("alert")).to_contain_text("exceeds")
    page.reload()
    expect(row).to_contain_text("Available: 1 · Low")
    page.get_by_role("link", name="Dashboard").click()
    expect(page.get_by_text("Sales: 1.00", exact=True)).to_be_visible()
    admin_orders = page.get_by_role("navigation").get_by_role("link", name="Manage Orders", exact=True)
    expect(admin_orders).to_have_count(1)
    expect(page.get_by_text("Orders: 2", exact=True)).to_be_visible()
    expect(page.get_by_text("Pocket notebook · Low · Available: 1 · Reorder level: 1")).to_be_visible()
    page.screenshot(path=captures / "admin-dashboard.png")
    owner = tokens[results.index(201)]
    paid_id = request("/orders", owner)[1][0]["id"]
    admin_orders.click()
    page.get_by_role("link", name=f"Order #{paid_id}", exact=True).click()
    expect(page.get_by_text("Payment: Approved")).to_be_visible()
    page.get_by_role("button", name="Cancel order").click()
    expect(page.get_by_text("Payment: Reversed")).to_be_visible()
    expect(page.get_by_text("Order status: Cancelled")).to_be_visible()
    page.screenshot(path=captures / "admin-managed-order.png")
    assert request("/orders", owner)[1][0]["status"] == "Cancelled"
    assert product(last["name"])["stock"] == 1
    assert request(f"/admin/orders/{paid_id}/cancel", admin, "POST", {})[0] == 409
    page.get_by_role("link", name="Dashboard").click()
    expect(page.get_by_text("Sales: 0.00", exact=True)).to_be_visible()
    browser.close()

_, shopper = customer("admin-race@example.test")
assert request(f"/cart/items/{item['id']}", shopper, "POST", {"quantity": 1})[0] == 200
gate = Barrier(2)


def reduce():
    gate.wait(timeout=10)
    return request(stock_path + "/adjust", admin, "POST", {"delta": -1})[0]


with ThreadPoolExecutor(max_workers=2) as pool:
    checkout_result = pool.submit(compete, shopper)
    reduction_result = pool.submit(reduce)
    outcome = (checkout_result.result(), reduction_result.result())
assert outcome in ((201, 409), (409, 204)), outcome
assert product(item["name"])["stock"] == 0
assert len(request("/orders", shopper)[1]) == (outcome[0] == 201)
assert len(request("/cart", shopper)[1]["items"]) == (outcome[0] == 409)
print("Admin reports and inventory verified. Last-unit checkout and adjustment:", outcome)

# Two actors, one eligible order and a single available unit.
assert request(f"/cart/items/{last['id']}", owner, "POST", {"quantity": 1})[0] == 200
status, receipt = request("/orders", owner, "POST", {"deliveryAddress": "42 Demo Lane", "simulation": "approve"})
assert status == 201 and product(last["name"])["stock"] == 0
order_id = receipt["id"]
gate = Barrier(2)


def cancel_simultaneously(path, bearer):
    gate.wait(timeout=10)
    return request(f"{path}/{order_id}/cancel", bearer, "POST", {})[0]


with ThreadPoolExecutor(max_workers=2) as pool:
    first = pool.submit(cancel_simultaneously, "/orders", owner)
    second = pool.submit(cancel_simultaneously, "/admin/orders", admin)
    codes = [first.result(), second.result()]
assert sorted(codes) == [204, 409], codes
assert product(last["name"])["stock"] == 1
order = request(f"/orders/{order_id}", owner)[1]
assert order["status"] == "Cancelled" and order["payment"]["status"] == "Reversed"
assert request(f"/admin/orders/{order_id}/cancel", owner, "POST", {})[0] == 403
print("Concurrent customer/admin cancellation returned", codes, "and restored exactly one unit.")
