import { test, expect } from "@playwright/test";
for (const width of [1440, 390]) {
  test("operations " + width, async ({ page }) => {
    await page.setViewportSize({ width, height: 950 });
    const errors: string[] = [];
    page.on("pageerror", (e) => errors.push(e.message));
    await page.goto(process.env.PANEL_URL || "http://localhost:5173");
    await page.getByRole("button", { name: "Every delivery in view." }).click();
    await expect(
      page.getByRole("button", { name: "Every delivery in view." }),
    ).toHaveAttribute("aria-current", "true");
    await page.getByLabel("Username").fill("admin");
    await page.getByLabel("Language").selectOption("es");
    await expect(page.getByLabel("Usuario")).toHaveValue("admin");
    await expect(
      page.getByText("Iniciar sesión", { exact: true }),
    ).toBeVisible();
    await page.getByLabel("Idioma").selectOption("en");
    await page.getByLabel("Username").fill("admin", { timeout: 5000 });
    await page.getByLabel("Password").fill(process.env.ADMIN_PASSWORD!);
    await page.getByText("Sign in", { exact: true }).click();
    await expect(page.getByRole("heading", { name: "Overview" })).toBeVisible();
    await expect(page.locator(".charts .recharts-line-curve")).toHaveCount(2);
    await expect(
      page.locator(".charts .recharts-responsive-container"),
    ).toBeVisible();
    await expect(page.locator(".statusChart")).toBeVisible();
    await page.screenshot({
      path: "/tmp/flow" + width + ".png",
      fullPage: true,
    });
    if (width === 1440) {
      await page.getByLabel("Language").selectOption("es");
      await expect(
        page.getByRole("heading", { name: "Resumen" }),
      ).toBeVisible();
      await page.getByLabel("Idioma").selectOption("en");
      await expect(
        page.getByRole("navigation").getByRole("link", { name: "Events" }),
      ).toBeVisible();
      await page.getByRole("link", { name: /Events received/ }).click();
      await expect(page.getByText(/1440 min/)).toBeVisible();
      await page.getByRole("link", { name: "Overview" }).click();
      await page
        .getByRole("link", { name: /Review failed deliveries/ })
        .click();
      await expect(
        page.getByRole("heading", { name: "Dead Letter" }),
      ).toBeVisible();
      await page.getByRole("link", { name: "Overview" }).click();
    }
    await page.getByText("Run simulation").click();
    await page
      .getByLabel("Event type")
      .selectOption("invoice.requested", { timeout: 3000 });
    await page.getByLabel("Priority").selectOption("normal");
    await page.getByLabel("Event count").fill("2");
    await page.getByText("Start simulation").click();
    await expect(
      page.getByRole("cell", { name: "Completed" }).first(),
    ).toBeVisible({
      timeout: 15000,
    });
    await expect(
      page.getByRole("cell", { name: "invoice.requested" }).first(),
    ).toBeVisible({
      timeout: 12000,
    });
    await page
      .getByRole("link", { name: width === 390 ? /Invoice request/ : /evt-/ })
      .first()
      .click();
    await expect(page.getByText("Delivery attempts")).toBeVisible();
    if (width === 1440) {
      await page.reload();
      await expect(page.getByText("Delivery attempts")).toBeVisible();
      for (const [name, content] of [
        ["Integrations", "Service destinations"],
        ["Queues", "Broker and outbox"],
        ["Audit Logs", "Recent activity"],
        ["Settings", "Account"],
      ]) {
        await page.getByRole("link", { name, exact: true }).click();
        await expect(
          page.getByRole("heading", { name: content }),
        ).toBeVisible();
        if (name === "Integrations") {
          await page
            .getByRole("button", { name: "Test connection" })
            .first()
            .click({ timeout: 3000 });
          await expect(page.getByText("Connection successful")).toBeVisible();
          await page
            .getByRole("button", { name: "Edit", exact: true })
            .first()
            .click();
          await expect(page.getByLabel("Timeout (ms)")).toBeVisible();
          await page.getByRole("button", { name: "Cancel" }).click();
        }
      }
    }
    if (width < 600) {
      const menu = page.getByLabel("Toggle navigation");
      await expect(menu).toHaveAttribute("aria-expanded", "false");
      await menu.press("Enter");
      await expect(
        page.getByRole("navigation").getByRole("link", { name: "Events" }),
      ).toBeVisible();
      await menu.press("Escape");
      await expect(menu).toHaveAttribute("aria-expanded", "false");
      await expect(menu).toBeFocused();
    }
    await page.getByRole("button", { name: "Logout" }).click();
    await expect(page.getByText("Sign in")).toBeVisible();
    await expect(page).toHaveURL(/\/login$/);
    await page.goto(new URL("/settings", page.url()).href);
    await expect(page).toHaveURL(/\/login$/);
    expect(errors).toEqual([]);
  });
}
