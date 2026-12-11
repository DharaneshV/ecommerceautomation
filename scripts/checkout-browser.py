"""Verify checkout using synthetic accounts on the disposable CI server."""
import json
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
