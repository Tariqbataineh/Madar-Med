(() => {
    const header = document.querySelector(".madar-header");
    const drawer = document.querySelector("#madar-cart-drawer");
    const cartItem = header?.querySelector("#topcartlink");
    const menus = [...document.querySelectorAll("[data-madar-disclosure]")];
    const offlineMessage = document.querySelector("[data-madar-offline]");

    if (offlineMessage) {
        const updateConnection = () => { offlineMessage.hidden = navigator.onLine; };
        window.addEventListener("online", updateConnection);
        window.addEventListener("offline", updateConnection);
        updateConnection();
    }

    const scriptUrl = document.currentScript?.src;
    if (scriptUrl) {
        const styleChat = () => {
            const chat = document.querySelector('[id^="asyntai-widget-host-"]')?.shadowRoot;
            if (!chat?.querySelector(".mccs-chat-trigger"))
                return false;

            if (!chat.querySelector("#madar-chat-theme")) {
                const link = document.createElement("link");
                link.id = "madar-chat-theme";
                link.rel = "stylesheet";
                link.href = new URL("../css/madar-chat.css", scriptUrl).href;
                chat.append(link);
            }
            return true;
        };

        if (!styleChat()) {
            const observer = new MutationObserver(() => { if (styleChat()) observer.disconnect(); });
            observer.observe(document.body, { childList: true, subtree: true });
            window.addEventListener("load", styleChat, { once: true });
            setTimeout(() => { styleChat(); observer.disconnect(); }, 12000);
        }
    }

    menus.forEach(menu => {
        menu.addEventListener("toggle", () => {
            if (menu.open)
                menus.filter(other => other !== menu).forEach(other => { other.open = false; });
        });
    });

    document.addEventListener("click", event => {
        menus.filter(menu => menu.open && !menu.contains(event.target)).forEach(menu => { menu.open = false; });
    });

    header?.addEventListener("keydown", event => {
        if (event.key !== "Escape")
            return;

        const menu = menus.find(item => item.open);
        if (menu) {
            menu.open = false;
            menu.querySelector("summary")?.focus();
        }
    });

    if (drawer?.showModal && drawer.querySelector("#flyout-cart") && cartItem) {
        const describeDrawer = () => {
            const link = cartItem.querySelector("a");
            link?.setAttribute("aria-haspopup", "dialog");
            link?.setAttribute("aria-controls", drawer.id);
        };
        describeDrawer();
        new MutationObserver(describeDrawer).observe(cartItem, { childList: true });
        cartItem.addEventListener("click", event => {
            if (!event.target.closest("a") || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey)
                return;

            event.preventDefault();
            if (!drawer.open)
                drawer.showModal();
        });
        drawer.addEventListener("click", event => {
            if (event.target === drawer) {
                const bounds = drawer.getBoundingClientRect();
                if (event.clientX < bounds.left || event.clientX > bounds.right)
                    drawer.close();
            }
        });
    }

    const steps = document.querySelector("#checkout-steps");
    if (steps) {
        const updateSteps = () => {
            steps.querySelectorAll(":scope > li").forEach(step => {
                const title = step.querySelector(".step-title");
                const panel = step.querySelector(".step[id]");
                if (!title || !panel)
                    return;

                const active = step.classList.contains("active");
                const available = active || step.classList.contains("allow");
                title.setAttribute("role", "button");
                title.setAttribute("aria-controls", panel.id);
                title.setAttribute("aria-expanded", String(active));
                title.setAttribute("aria-disabled", String(!available));
                title.tabIndex = available ? 0 : -1;
                if (active)
                    title.setAttribute("aria-current", "step");
                else
                    title.removeAttribute("aria-current");
            });
        };

        updateSteps();
        new MutationObserver(updateSteps).observe(steps, { attributes: true, attributeFilter: ["class"], subtree: true });
        steps.addEventListener("keydown", event => {
            const title = event.target.closest('.step-title[aria-disabled="false"]');
            if (title && (event.key === "Enter" || event.key === " ")) {
                event.preventDefault();
                title.click();
            }
        });
        steps.querySelectorAll(".please-wait").forEach(status => status.setAttribute("role", "status"));
    }

    document.querySelectorAll("[data-copy-code]").forEach(button => {
        button.addEventListener("click", async () => {
            const status = button.parentElement.querySelector("[role=status]");
            const code = button.dataset.copyCode;
            try {
                await navigator.clipboard.writeText(code);
                status.textContent = button.dataset.copyOk;
            } catch {
                const selection = window.getSelection();
                const range = document.createRange();
                range.selectNodeContents(button.querySelector("bdi"));
                selection.removeAllRanges();
                selection.addRange(range);
                status.textContent = button.dataset.copyError;
            }
        });
    });
})();
