import { test, expect } from "@playwright/test";
test("guest guide and scoped simulation", async ({ page }) => {
  await page.goto(process.env.PANEL_URL || "http://localhost:5173");
  await page
    .getByRole("button", { name: "Explore as guest" })
    .click({ timeout: 4000 });
  await expect(page.getByText(/Guest /)).toBeVisible();
  await page.getByRole("button", { name: "Run sample order" }).click();
  await expect(
    page.getByRole("cell", { name: "Completed" }).first(),
  ).toBeVisible({ timeout: 12000 });
  await page.getByRole("button", { name: "Test duplicates" }).click();
  await page.getByRole("button", { name: "Send failed invoice" }).click();
  await page
    .getByLabel("Filter by event type")
    .selectOption("invoice.requested");
  await expect(
    page.getByRole("cell", { name: "Dead letter" }).first(),
  ).toBeVisible({ timeout: 15000 });
  await expect(page.getByText("order.created", { exact: true })).toHaveCount(0);
  await page.getByRole("button", { name: "Inspect dead letter" }).click();
  await expect(
    page.getByRole("heading", { name: "Dead Letter" }),
  ).toBeVisible();
  await expect(page.getByText(/limited access/i)).toBeVisible();
  await page.getByRole("link", { name: "Integrations" }).click();
  await expect(page.getByText("Service destinations")).toBeVisible();
  await expect(page.getByText("New integration")).toHaveCount(0);
  await page.reload();
  await expect(page.getByText(/Guest /)).toBeVisible();
  await page.getByRole("button", { name: "Logout" }).click();
  await expect(page.getByText("Sign in", { exact: true })).toBeVisible();
});
