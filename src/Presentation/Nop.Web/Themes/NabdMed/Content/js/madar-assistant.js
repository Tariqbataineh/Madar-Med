(() => {
    const root = document.querySelector("[data-madar-assistant]");
    if (!root) return;

    const ar = root.dataset.ar === "true";
    const launch = root.querySelector(".madar-assistant-launch");
    const panel = root.querySelector(".madar-assistant-panel");
    const log = root.querySelector(".madar-assistant-log");
    const form = root.querySelector("form");
    const input = form.elements.message;
    const send = form.querySelector("[type=submit]");
    const voice = form.querySelector("[data-assistant-voice]");
    const status = root.querySelector("[data-assistant-status]");
    const token = form.elements.__RequestVerificationToken.value;
    const SpeechRecognition = window.SpeechRecognition || window.webkitSpeechRecognition;
    let previousQuery = "";
    let previousItems = [];
    let busy = false;
    let cartBusy = false;
    let voiceMode = false;
    let recognition;
    let isListening = false;
    let heardVoice = false;
    const startVoiceLabel = voice.textContent.trim();

    function node(tag, text, className) {
        const element = document.createElement(tag);
        element.textContent = text;
        if (className) element.className = className;
        return element;
    }

    function append(text, className) {
        const paragraph = node("p", text, className);
        paragraph.dir = "auto";
        log.append(paragraph);
        log.scrollTop = log.scrollHeight;
    }

    function localPath(value) {
        if (typeof value !== "string" || !value.startsWith("/") || value.startsWith("//")) return null;
        const url = new URL(value, location.origin);
        return url.origin === location.origin ? url.pathname + url.search + url.hash : null;
    }

    function addLink(parent, label, value) {
        const path = localPath(value);
        if (!path) return;
        const link = node("a", label);
        link.href = path;
        parent.append(link);
    }

    function setOpen(open) {
        panel.hidden = !open;
        launch.setAttribute("aria-expanded", String(open));
        if (open) input.focus();
        else {
            stopVoice();
            launch.focus();
        }
    }

    launch.addEventListener("click", () => setOpen(panel.hidden));
    root.querySelector("[data-assistant-close]").addEventListener("click", () => setOpen(false));
    root.addEventListener("keydown", event => {
        if (event.key === "Escape" && !panel.hidden) setOpen(false);
    });

    async function addItem(item, replyInArabic, button) {
        const path = localPath(item.cart);
        if (!path) return;
        if (cartBusy || window.AjaxCart?.loadWaiting) {
            append(replyInArabic ? "في تحديث للسلة قيد التنفيذ. جرّب بعد لحظة." :
                "The cart is updating. Try again in a moment.", "madar-assistant-reply");
            return;
        }
        cartBusy = true;
        if (button) button.disabled = true;
        try {
            const response = await fetch(path, {
                method: "POST",
                body: new URLSearchParams({ __RequestVerificationToken: token }),
                credentials: "same-origin",
                signal: AbortSignal.timeout(22000)
            });
            if (!response.ok) throw new Error("Cart request failed");
            const result = await response.json();
            if (result.redirect) {
                const destination = localPath(result.redirect);
                if (destination) {
                    append(replyInArabic ? "افتح صفحة المنتج لاختيار المواصفات وإكمال الإضافة." :
                        "Open the product page to choose options and finish adding it.", "madar-assistant-reply");
                    if (button) location.assign(destination);
                    else addLink(log, item.name, destination);
                }
                return;
            }
            if (window.AjaxCart) window.AjaxCart.success_process(result);
            const message = result.success
                ? (replyInArabic ? `انضاف لسلتك: ${item.name}.` : `Added to your cart: ${item.name}.`)
                : (replyInArabic ? "ما انضاف المنتج. راجع خياراته وتوفّره في صفحة المنتج." : "The item could not be added. Check available options on the product page.");
            append(message, "madar-assistant-reply");
            if (voiceMode) speak(message);
        } catch {
            append(replyInArabic ? "تعذّرت الإضافة. افحص السلة قبل إعادة المحاولة." : "Couldn’t confirm the change. Check your cart before trying again.", "madar-assistant-reply");
        } finally {
            if (button) button.disabled = false;
            cartBusy = false;
        }
    }

    async function showReply(result) {
        if (typeof result?.text !== "string" || !result.text.trim()) {
            throw new Error("Assistant returned an empty reply");
        }
        const replyInArabic = /[\u0600-\u06ff]/.test(result.text);
        if (!result.addPrevious && !result.keepSelection) {
            previousQuery = result.query || "";
            previousItems = result.items || [];
        }
        const itemIndex = result.itemNumber ? result.itemNumber - 1 : previousItems.length === 1 ? 0 : -1;
        const item = result.addPrevious || result.addMatched ? previousItems[itemIndex] : null;
        if (item) {
            if (item.cart) await addItem(item, replyInArabic);
            else {
                append(replyInArabic ? "الإضافة متاحة من صفحة المنتج إذا كان قابلًا للشراء." :
                    "Check the product page for purchase options.", "madar-assistant-reply");
                addLink(log, item.name, item.url);
            }
            return;
        }
        append(result.text, "madar-assistant-reply");
        for (const item of result.items || []) {
            const card = node("article", "", "madar-assistant-item");
            addLink(card, item.name, item.url);
            if (item.price) card.append(node("span", item.price));
            if (item.cart) {
                const button = node("button", replyInArabic ? "أضف للسلة" : "Add to cart");
                button.type = "button";
                button.addEventListener("click", () => addItem(item, replyInArabic, button));
                card.append(button);
            }
            log.append(card);
        }
        for (const offer of result.offers || []) {
            const line = node("p", "", "madar-assistant-item");
            line.append(node("strong", offer.code), node("span", offer.detail));
            const copy = node("button", ar ? "نسخ" : "Copy");
            copy.type = "button";
            copy.addEventListener("click", async () => {
                try {
                    await navigator.clipboard.writeText(offer.code);
                    status.textContent = ar ? "تم النسخ" : "Copied";
                } catch {
                    status.textContent = offer.code;
                }
            });
            line.append(copy);
            log.append(line);
        }
        if (result.link) addLink(log, result.label, result.link);
        log.scrollTop = log.scrollHeight;
        if (voiceMode) {
            const priced = (result.items || []).slice(0, 2).map(item => [item.name, item.price].filter(Boolean).join(". ")).join(". ");
            speak([result.text, priced].filter(Boolean).join(" "));
        }
    }

    async function ask(message) {
        message = message.trim();
        if (!message || busy) return;
        busy = true;
        send.disabled = true;
        input.value = "";
        append(message, "madar-assistant-question");
        status.textContent = ar ? "لحظة، براجع بيانات المتجر…" : "Checking the store…";
        try {
            const response = await fetch(root.dataset.messageUrl, {
                method: "POST",
                body: new URLSearchParams({ message, previousQuery, language: ar ? "ar" : "en", __RequestVerificationToken: token }),
                credentials: "same-origin",
                signal: AbortSignal.timeout(22000)
            });
            if (!response.ok) throw new Error("Assistant request failed");
            await showReply(await response.json());
            status.textContent = "";
        } catch {
            input.value = message;
            status.textContent = ar ? "تعذّر الرد. اضغط إرسال للمحاولة من جديد." : "Couldn’t reply. Select Send to try again.";
        } finally {
            send.disabled = false;
            busy = false;
        }
    }

    form.addEventListener("submit", event => {
        event.preventDefault();
        void ask(input.value);
    });
    root.querySelectorAll("[data-prompt]").forEach(button => button.addEventListener("click", () => void ask(button.dataset.prompt)));

    function stopVoice() {
        voiceMode = false;
        voice.setAttribute("aria-pressed", "false");
        voice.textContent = startVoiceLabel;
        isListening = false;
        recognition?.abort();
        window.speechSynthesis?.cancel();
        status.textContent = "";
    }

    function listen() {
        if (!voiceMode || panel.hidden || isListening) return;
        try {
            recognition.start();
        } catch {
            stopVoice();
        }
    }

    function speak(text) {
        if (!voiceMode || !window.speechSynthesis) return;
        const utterance = new SpeechSynthesisUtterance(text);
        utterance.lang = /[\u0600-\u06ff]/.test(text) ? "ar-JO" : "en-US";
        utterance.onend = listen;
        utterance.onerror = () => { if (voiceMode) stopVoice(); };
        window.speechSynthesis.cancel();
        window.speechSynthesis.speak(utterance);
    }

    if (SpeechRecognition && window.speechSynthesis) {
        voice.hidden = false;
        recognition = new SpeechRecognition();
        recognition.lang = ar ? "ar-JO" : "en-US";
        recognition.interimResults = true;
        recognition.onstart = () => {
            heardVoice = false;
            isListening = true;
            status.textContent = ar ? "عم بسمعك…" : "Listening…";
        };
        recognition.onresult = event => {
            if (!voiceMode) return;
            const result = event.results[event.resultIndex];
            const transcript = result[0].transcript.trim();
            if (!transcript) return;
            input.value = transcript;
            if (result.isFinal && !heardVoice) {
                heardVoice = true;
                void ask(transcript);
            }
        };
        recognition.onend = () => {
            isListening = false;
            if (voiceMode && !heardVoice && !busy) {
                stopVoice();
                status.textContent = ar ? "ما سمعت تسجيل واضح. اضغط فويس وجرب من جديد." : "No speech was detected. Select Voice chat to try again.";
            }
        };
        recognition.onerror = event => {
            if (!voiceMode || event.error === "aborted") return;
            stopVoice();
            status.textContent = ar ? "الصوت غير متاح. تأكد من إذن المايك أو استخدم الكتابة." :
                "Voice is unavailable. Check microphone permission or use text.";
        };
        voice.addEventListener("click", () => {
            if (voiceMode) return stopVoice();
            if (busy) return;
            voiceMode = true;
            voice.setAttribute("aria-pressed", "true");
            voice.textContent = ar ? "إيقاف الصوت" : "Stop voice";
            listen();
        });
    }
})();
