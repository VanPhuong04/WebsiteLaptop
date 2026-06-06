const AI_CHAT_UI_STORAGE_KEY = "laptopshop_ai_chat_ui_v1";
let aiChatUiHistory = loadAiChatUiHistory();

function toggleAiChat() {
    const panel = document.getElementById("ai-chat-panel");
    if (!panel) return;

    panel.classList.toggle("ai-chat-hidden");

    if (!panel.classList.contains("ai-chat-hidden")) {
        setTimeout(() => {
            document.getElementById("ai-chat-input")?.focus();
            scrollAiChatToBottomLater();
        }, 100);
    }
}



function handleAiChatEnter(event) {
    if (event.key === "Enter") {
        event.preventDefault();
        sendAiChat();
    }
}

function quickAsk(message) {
    const input = document.getElementById("ai-chat-input");
    if (!input) return;

    input.value = message;
    sendAiChat();
}

async function sendAiChat() {
    const input = document.getElementById("ai-chat-input");
    const sendButton = document.getElementById("ai-chat-send");
    const messages = document.getElementById("ai-chat-messages");

    if (!input || !messages) return;

    const msg = input.value.trim();
    if (!msg) return;

    appendAiMessage("user", escapeHtml(msg));

    addAiChatUiHistory({
        role: "user",
        content: msg,
        suggestions: []
    });

    input.value = "";
    input.disabled = true;
    if (sendButton) sendButton.disabled = true;

    const loadingId = appendAiLoading();

    try {
        const response = await fetch("/Chatbot/Ask", {
            method: "POST",
            headers: {
                "Content-Type": "application/json"
            },
            body: JSON.stringify({
                message: msg
            })
        });

        removeAiLoading(loadingId);

        if (!response.ok) {
            const errorMsg = "Có lỗi xảy ra khi tư vấn. Bạn thử lại sau nhé.";
            appendAiMessage("bot", errorMsg);

            addAiChatUiHistory({
                role: "assistant",
                content: errorMsg,
                suggestions: []
            });

            return;
        }

        const data = await response.json();

        const botReply = data.reply || "Mình chưa có phản hồi phù hợp.";
        const suggestions = data.suggestions || [];

        appendAiMessage("bot", escapeHtml(botReply));

        if (suggestions.length > 0) {
            appendAiSuggestions(suggestions);
        }

        addAiChatUiHistory({
            role: "assistant",
            content: botReply,
            suggestions: suggestions
        });
    } catch (error) {
        removeAiLoading(loadingId);

        const errorMsg = "Không thể kết nối tới chatbot. Bạn kiểm tra lại server nhé.";
        appendAiMessage("bot", errorMsg);

        addAiChatUiHistory({
            role: "assistant",
            content: errorMsg,
            suggestions: []
        });
    } finally {
        input.disabled = false;
        if (sendButton) sendButton.disabled = false;
        input.focus();
        scrollAiChatToBottom();
    }
}

function appendAiMessage(role, htmlContent) {
    const messages = document.getElementById("ai-chat-messages");
    if (!messages) return;

    const wrapper = document.createElement("div");
    wrapper.className = role === "user" ? "ai-msg ai-msg-user" : "ai-msg ai-msg-bot";

    const content = document.createElement("div");
    content.className = "ai-msg-content";
    content.innerHTML = htmlContent;

    wrapper.appendChild(content);
    messages.appendChild(wrapper);

    scrollAiChatToBottom();
}

function appendAiLoading() {
    const messages = document.getElementById("ai-chat-messages");
    if (!messages) return "";

    const id = "ai-loading-" + Date.now();

    const wrapper = document.createElement("div");
    wrapper.className = "ai-msg ai-msg-bot";
    wrapper.id = id;

    const content = document.createElement("div");
    content.className = "ai-msg-content";
    content.innerHTML = `
        <span class="ai-loading">
            <span></span><span></span><span></span>
        </span>
    `;

    wrapper.appendChild(content);
    messages.appendChild(wrapper);

    scrollAiChatToBottom();

    return id;
}

function removeAiLoading(id) {
    if (!id) return;

    const element = document.getElementById(id);
    if (element) {
        element.remove();
    }
}

function appendAiSuggestions(suggestions) {
    const messages = document.getElementById("ai-chat-messages");
    if (!messages) return;

    const wrapper = document.createElement("div");
    wrapper.className = "ai-msg ai-msg-bot";

    const content = document.createElement("div");
    content.className = "ai-msg-content";
    content.innerHTML = `
        <div class="font-semibold mb-2">Laptop gợi ý:</div>
        <div class="ai-product-list">
            ${suggestions.map(item => renderAiProductCard(item)).join("")}
        </div>
    `;

    wrapper.appendChild(content);
    messages.appendChild(wrapper);

    scrollAiChatToBottom();
}

function renderAiProductCard(item) {
    const id = item.laptopId;
    const name = escapeHtml(item.name || "Laptop");
    const brand = escapeHtml(item.brand || "");
    const image = escapeAttribute(item.image || "/images/laptops/no_img.jpg");
    const price = formatVnd(item.price || 0);
    const score = item.score ? `${item.score}/100` : "";
    const reason = escapeHtml(item.reason || "");

    return `
        <div class="ai-product-card">
            <img class="ai-product-img"
                 src="${image}"
                 alt="${name}"
                 onerror="this.src='/images/laptops/no_img.jpg'" />

            <div class="ai-product-info">
                <div class="ai-product-name">${name}</div>

                <div class="ai-product-meta">
                    ${brand}${score ? " · Điểm phù hợp: " + score : ""}
                </div>

                <div class="ai-product-price">${price}</div>

                <div class="ai-product-reason">${reason}</div>

                <a class="ai-product-link" href="/Laptop/Details/${id}">
                    Xem chi tiết
                </a>
            </div>
        </div>
    `;
}

function scrollAiChatToBottom() {
    const messages = document.getElementById("ai-chat-messages");
    if (!messages) return;

    requestAnimationFrame(() => {
        messages.scrollTop = messages.scrollHeight;
    });
}

function scrollAiChatToBottomLater() {
    scrollAiChatToBottom();

    setTimeout(scrollAiChatToBottom, 100);
    setTimeout(scrollAiChatToBottom, 300);
    setTimeout(scrollAiChatToBottom, 600);
}

function formatVnd(value) {
    return new Intl.NumberFormat("vi-VN").format(value) + "đ";
}

function escapeHtml(value) {
    return String(value)
        .replaceAll("&", "&amp;")
        .replaceAll("<", "&lt;")
        .replaceAll(">", "&gt;")
        .replaceAll('"', "&quot;")
        .replaceAll("'", "&#039;");
}

function escapeAttribute(value) {
    return escapeHtml(value).replaceAll("`", "&#096;");
}



function addAiChatUiHistory(item) {
    aiChatUiHistory.push(item);

    aiChatUiHistory = aiChatUiHistory.slice(-20);

    saveAiChatUiHistory();
}

function saveAiChatUiHistory() {
    try {
        sessionStorage.setItem(AI_CHAT_UI_STORAGE_KEY, JSON.stringify(aiChatUiHistory));
    } catch (error) {
        console.warn("Không thể lưu lịch sử hiển thị chatbot:", error);
    }
}

function loadAiChatUiHistory() {
    try {
        const raw = sessionStorage.getItem(AI_CHAT_UI_STORAGE_KEY);

        if (!raw) {
            return [];
        }

        const parsed = JSON.parse(raw);

        if (!Array.isArray(parsed)) {
            return [];
        }

        return parsed.filter(item => item && item.role && item.content);
    } catch {
        return [];
    }
}

function renderStoredAiChatUiHistory() {
    const messages = document.getElementById("ai-chat-messages");

    if (!messages || !aiChatUiHistory || aiChatUiHistory.length === 0) {
        return;
    }

    messages.innerHTML = "";

    aiChatUiHistory.forEach(item => {
        if (item.role === "user") {
            appendAiMessage("user", escapeHtml(item.content));
        } else {
            appendAiMessage("bot", escapeHtml(item.content));

            if (item.suggestions && item.suggestions.length > 0) {
                appendAiSuggestions(item.suggestions);
            }
        }
    });

    scrollAiChatToBottomLater();
}

function clearAiChatUiHistory() {
    aiChatUiHistory = [];
    sessionStorage.removeItem(AI_CHAT_UI_STORAGE_KEY);

    const messages = document.getElementById("ai-chat-messages");

    if (messages) {
        messages.innerHTML = `
            <div class="ai-msg ai-msg-bot">
                <div class="ai-msg-content">
                    Xin chào! Bạn hãy cho mình biết nhu cầu mua laptop nhé.
                    <br />
                    Ví dụ: <b>“Em cần laptop học lập trình khoảng 20 triệu, RAM 16GB”</b>
                </div>
            </div>
        `;
    }
}



const COMPARE_POPUP_CLOSED_KEY = "compare_popup_closed";

function closeComparePopup() {
    const popup = document.getElementById("comparePopup");
    const button = document.getElementById("compareFloatingButton");

    if (popup) {
        popup.classList.add("hidden");
    }

    if (button) {
        button.classList.remove("hidden");
    }

    sessionStorage.setItem(COMPARE_POPUP_CLOSED_KEY, "true");
}

function openComparePopup() {
    const popup = document.getElementById("comparePopup");
    const button = document.getElementById("compareFloatingButton");

    if (popup) {
        popup.classList.remove("hidden");
    }

    if (button) {
        button.classList.add("hidden");
    }

    sessionStorage.setItem(COMPARE_POPUP_CLOSED_KEY, "false");
}

function initComparePopupState() {
    const popup = document.getElementById("comparePopup");
    const button = document.getElementById("compareFloatingButton");

    if (!popup || !button) {
        return;
    }

    const isClosed = sessionStorage.getItem(COMPARE_POPUP_CLOSED_KEY) === "true";

    if (isClosed) {
        popup.classList.add("hidden");
        button.classList.remove("hidden");
    } else {
        popup.classList.remove("hidden");
        button.classList.add("hidden");
    }
}



function initCompareAjax() {
    document.addEventListener("submit", async function (event) {
        const form = event.target;

        if (!(form instanceof HTMLFormElement)) {
            return;
        }

        const action = form.getAttribute("action") || "";
        if (form.classList.contains("compare-page-form")) {
            return;
        }

        const isCompareForm =
            form.classList.contains("compare-form") ||
            form.classList.contains("compare-remove-form") ||
            action.includes("/Compare/Add") ||
            action.includes("/Compare/Remove") ||
            action.includes("/Compare/Clear");

        if (!isCompareForm) {
            return;
        }

        event.preventDefault();

        await submitCompareFormAjax(form);
    });
}

async function submitCompareFormAjax(form) {
    const submitButton = form.querySelector("button[type='submit']");
    const action = form.getAttribute("action") || "";
    const isAddAction = action.includes("/Compare/Add");

    if (submitButton) {
        submitButton.disabled = true;
        submitButton.classList.add("opacity-60", "cursor-not-allowed");
    }

    try {
        const response = await fetch(form.action, {
            method: "POST",
            headers: {
                "X-Requested-With": "XMLHttpRequest"
            },
            body: new FormData(form)
        });

        if (!response.ok) {
            showCompareToast("Có lỗi xảy ra khi xử lý so sánh.", "error");
            return;
        }

        const data = await response.json();

        showCompareToast(data.message || "Đã cập nhật danh sách so sánh.", data.type || "success");

        if (isAddAction && data.success) {
            sessionStorage.setItem(COMPARE_POPUP_CLOSED_KEY, "false");
        }

        updateComparePopup(data);
    } catch (error) {
        showCompareToast("Không thể kết nối tới chức năng so sánh.", "error");
    } finally {
        if (submitButton) {
            submitButton.disabled = false;
            submitButton.classList.remove("opacity-60", "cursor-not-allowed");
        }
    }
}

function updateComparePopup(data) {
    const oldPopup = document.getElementById("comparePopup");
    const oldButton = document.getElementById("compareFloatingButton");

    if (oldPopup) {
        oldPopup.remove();
    }

    if (oldButton) {
        oldButton.remove();
    }

    if (!data || !data.items || data.items.length === 0) {
        sessionStorage.setItem(COMPARE_POPUP_CLOSED_KEY, "false");
        return;
    }

    const isClosed = sessionStorage.getItem(COMPARE_POPUP_CLOSED_KEY) === "true";
    const html = buildComparePopupHtml(data, isClosed);

    document.body.insertAdjacentHTML("beforeend", html);
}

function buildComparePopupHtml(data, isClosed) {
    const items = data.items || [];
    const selectedCount = data.selectedCount || items.length;
    const maxCompare = data.maxCompare || 3;
    const canCompare = data.canCompare === true;
    const token = getAntiForgeryToken();

    let slotsHtml = "";

    for (let i = 0; i < maxCompare; i++) {
        if (i < items.length) {
            const item = items[i];
            const name = escapeHtml(item.name || "Laptop");
            const image = escapeAttribute(item.image || "/images/laptops/no_img.jpg");

            slotsHtml += `
                <div class="relative bg-white border border-outline-variant rounded-lg p-2 group transition-all hover:shadow-md">
                    <form action="/Compare/Remove"
                          method="post"
                          class="compare-remove-form absolute -top-2 -right-2 z-10">
                        ${token ? `<input type="hidden" name="__RequestVerificationToken" value="${escapeAttribute(token)}" />` : ""}
                        <input type="hidden" name="laptopId" value="${item.laptopId}" />

                        <button type="submit"
                                class="bg-error text-white rounded-full p-1 shadow-sm opacity-100 md:opacity-0 md:group-hover:opacity-100 transition-opacity">
                            <span class="material-symbols-outlined text-[16px]">close</span>
                        </button>
                    </form>

                    <a href="/Laptop/Details/${item.laptopId}" class="no-underline">
                        <div class="h-[90px] mb-2 overflow-hidden rounded bg-white flex items-center justify-center">
                            <img src="${image}"
                                 alt="${name}"
                                 class="object-contain w-full h-full"
                                 onerror="this.src='/images/laptops/no_img.jpg'" />
                        </div>

                        <p class="text-xs text-on-surface font-semibold line-clamp-2 min-h-[34px]">
                            ${name}
                        </p>
                    </a>
                </div>
            `;
        } else {
            slotsHtml += `
                <div class="border-2 border-dashed border-outline-variant rounded-lg p-2 flex flex-col items-center justify-center bg-surface-container-low min-h-[130px]">
                    <div class="w-10 h-10 rounded-full bg-surface-container-highest flex items-center justify-center mb-3 text-on-surface-variant">
                        <span class="material-symbols-outlined">add</span>
                    </div>

                    <span class="text-sm text-on-surface-variant font-medium">
                        Ô trống
                    </span>

                    <span class="text-xs text-on-surface-variant text-center mt-1">
                        Chọn thêm sản phẩm từ danh sách
                    </span>
                </div>
            `;
        }
    }

    return `
        <div id="comparePopup"
             class="${isClosed ? "hidden " : ""}fixed bottom-4 left-1/2 -translate-x-1/2 w-full max-w-[1100px] px-4 z-50">
            <div class="bg-white border border-outline-variant rounded-xl shadow-[0px_12px_24px_rgba(0,0,0,0.1)] overflow-hidden">

                <div class="px-5 py-2 border-b border-outline-variant flex justify-between items-center bg-surface-container-low">
                    <div>
                        <h3 class="text-[20px] font-semibold text-primary">
                            So sánh sản phẩm
                        </h3>
                        <p class="text-sm text-on-surface-variant">
                            Chọn tối đa ${maxCompare} laptop để so sánh
                        </p>
                    </div>

                    <button type="button"
                            onclick="closeComparePopup()"
                            class="text-on-surface-variant hover:bg-surface-variant p-1 rounded-full transition-colors">
                        <span class="material-symbols-outlined">close</span>
                    </button>
                </div>

                <div class="p-4">
                    <div class="grid grid-cols-1 md:grid-cols-4 gap-6 items-center">

                        <div class="md:col-span-3 grid grid-cols-1 sm:grid-cols-3 gap-3">
                            ${slotsHtml}
                        </div>

                        <div class="flex flex-col gap-3">
                            <p class="text-sm text-secondary italic leading-tight">
                                Bạn cần chọn ít nhất 2 sản phẩm để bắt đầu so sánh
                            </p>

                            <div class="flex flex-col gap-2">
                                ${canCompare
            ? `
                                            <a href="/Compare/Index"
                                               class="w-full h-[42px] bg-primary text-white font-semibold rounded-lg flex items-center justify-center gap-1 hover:opacity-90 active:scale-[0.98] transition-all no-underline">
                                                <span class="material-symbols-outlined">compare_arrows</span>
                                                So sánh ngay
                                            </a>
                                        `
            : `
                                            <button type="button"
                                                    disabled
                                                    class="w-full h-[42px] bg-surface-container-high text-on-surface-variant font-semibold rounded-lg flex items-center justify-center gap-1 cursor-not-allowed">
                                                <span class="material-symbols-outlined">compare_arrows</span>
                                                So sánh ngay
                                            </button>
                                        `
        }

                                <button type="button"
                                        onclick="closeComparePopup()"
                                        class="w-full h-[42px] bg-secondary-container text-on-secondary-container font-semibold rounded-lg hover:bg-secondary-fixed-dim active:scale-[0.98] transition-all">
                                    Đóng
                                </button>
                            </div>
                        </div>

                    </div>
                </div>
            </div>
        </div>

        <button id="compareFloatingButton"
                type="button"
                onclick="openComparePopup()"
                class="${isClosed ? "" : "hidden "}fixed bottom-6 left-5 z-[9998] bg-primary text-white rounded-full shadow-[0px_8px_20px_rgba(0,63,135,0.3)] px-4 py-2 text-sm font-semibold items-center gap-1.5 hover:bg-primary-container active:scale-[0.98] transition-all">
            <span class="material-symbols-outlined text-[20px]">compare_arrows</span>
            <span>So sánh (${selectedCount})</span>
        </button>
    `;
}

function getAntiForgeryToken() {
    const tokenInput = document.querySelector("input[name='__RequestVerificationToken']");
    return tokenInput ? tokenInput.value : "";
}

function showCompareToast(message, type) {
    let toast = document.getElementById("compareToast");

    if (!toast) {
        toast = document.createElement("div");
        toast.id = "compareToast";
        document.body.appendChild(toast);
    }

    let background = "#16a34a";

    if (type === "error") {
        background = "#dc2626";
    } else if (type === "info") {
        background = "#2563eb";
    }

    toast.textContent = message;

    toast.style.cssText = `
        position: fixed;
        right: 24px;
        bottom: 92px;
        z-index: 10000;
        max-width: 360px;
        padding: 12px 16px;
        border-radius: 12px;
        background: ${background};
        color: white;
        font-size: 14px;
        font-weight: 600;
        box-shadow: 0 10px 28px rgba(0,0,0,0.22);
        opacity: 1;
        transform: translateY(0);
        transition: opacity .25s ease, transform .25s ease;
    `;

    clearTimeout(window.compareToastTimer);

    window.compareToastTimer = setTimeout(function () {
        toast.style.opacity = "0";
        toast.style.transform = "translateY(8px)";
    }, 2200);
}


let pendingCompareClearForm = null;

function initCompareClearConfirm() {
    document.addEventListener("submit", function (event) {
        const form = event.target;

        if (!(form instanceof HTMLFormElement)) {
            return;
        }

        if (!form.classList.contains("compare-clear-form")) {
            return;
        }

        event.preventDefault();

        pendingCompareClearForm = form;

        const modal = document.getElementById("compareClearConfirmModal");

        if (modal) {
            modal.classList.remove("hidden");
            modal.classList.add("flex");
        }
    });

    const confirmButton = document.getElementById("confirmCompareClearBtn");

    if (confirmButton) {
        confirmButton.addEventListener("click", function () {
            if (pendingCompareClearForm) {
                pendingCompareClearForm.submit();
            }
        });
    }
}

function closeCompareClearConfirm() {
    pendingCompareClearForm = null;

    const modal = document.getElementById("compareClearConfirmModal");

    if (modal) {
        modal.classList.add("hidden");
        modal.classList.remove("flex");
    }
}



function initCartAjax() {
    document.addEventListener("submit", async function (event) {
        const form = event.target;

        if (!(form instanceof HTMLFormElement)) {
            return;
        }

        const action = form.getAttribute("action") || "";

        const isCartAddForm =
            form.classList.contains("cart-add-form") ||
            action.includes("/Cart/Add");

        if (!isCartAddForm) {
            return;
        }

        event.preventDefault();

        await submitCartAddFormAjax(form);
    });
}

async function submitCartAddFormAjax(form) {
    const submitButton = form.querySelector("button[type='submit']");

    if (submitButton) {
        submitButton.disabled = true;
        submitButton.classList.add("opacity-60", "cursor-not-allowed");
    }

    try {
        const response = await fetch(form.action, {
            method: "POST",
            headers: {
                "X-Requested-With": "XMLHttpRequest"
            },
            body: new FormData(form)
        });

        if (!response.ok) {
            showCartToast("Có lỗi xảy ra khi thêm giỏ hàng.", "error");
            return;
        }

        const data = await response.json();

        showCartToast(data.message || "Đã thêm laptop vào giỏ hàng.", data.type || "success");

        if (typeof data.cartCount !== "undefined") {
            updateCartBadge(data.cartCount);
        }
    } catch (error) {
        showCartToast("Không thể kết nối tới giỏ hàng.", "error");
    } finally {
        if (submitButton) {
            submitButton.disabled = false;
            submitButton.classList.remove("opacity-60", "cursor-not-allowed");
        }
    }
}

function updateCartBadge(cartCount) {
    const badge = document.getElementById("cartCountBadge");

    if (!badge) {
        return;
    }

    const count = parseInt(cartCount);

    if (!isNaN(count) && count > 0) {
        badge.textContent = count;
        badge.classList.remove("hidden");
    } else {
        badge.textContent = "0";
        badge.classList.add("hidden");
    }
}

function showCartToast(message, type) {
    let toast = document.getElementById("cartToast");

    if (!toast) {
        toast = document.createElement("div");
        toast.id = "cartToast";
        document.body.appendChild(toast);
    }

    let background = "#16a34a";

    if (type === "error") {
        background = "#dc2626";
    } else if (type === "info") {
        background = "#2563eb";
    }

    toast.textContent = message;

    toast.style.cssText = `
        position: fixed;
        right: 24px;
        bottom: 92px;
        z-index: 10000;
        max-width: 360px;
        padding: 12px 16px;
        border-radius: 12px;
        background: ${background};
        color: white;
        font-size: 14px;
        font-weight: 600;
        box-shadow: 0 10px 28px rgba(0,0,0,0.22);
        opacity: 1;
        transform: translateY(0);
        transition: opacity .25s ease, transform .25s ease;
    `;

    clearTimeout(window.cartToastTimer);

    window.cartToastTimer = setTimeout(function () {
        toast.style.opacity = "0";
        toast.style.transform = "translateY(8px)";
    }, 2200);
}





let pendingCartRemoveForm = null;

function initCartRemoveAjax() {
    document.addEventListener("submit", function (event) {
        const form = event.target;

        if (!(form instanceof HTMLFormElement)) {
            return;
        }

        const action = form.getAttribute("action") || "";

        const isCartRemoveForm =
            form.classList.contains("cart-remove-form") ||
            action.includes("/Cart/Remove");

        if (!isCartRemoveForm) {
            return;
        }

        event.preventDefault();

        openCartRemoveConfirm(form);
    });

    const confirmButton = document.getElementById("confirmCartRemoveBtn");

    if (confirmButton) {
        confirmButton.addEventListener("click", async function () {
            if (pendingCartRemoveForm) {
                await submitCartRemoveFormAjax(pendingCartRemoveForm);
            }
        });
    }
}

function openCartRemoveConfirm(form) {
    pendingCartRemoveForm = form;

    const modal = document.getElementById("cartRemoveConfirmModal");

    if (modal) {
        modal.classList.remove("hidden");
    }
}

function closeCartRemoveConfirm() {
    pendingCartRemoveForm = null;

    const modal = document.getElementById("cartRemoveConfirmModal");

    if (modal) {
        modal.classList.add("hidden");
    }
}

async function submitCartRemoveFormAjax(form) {
    const confirmButton = document.getElementById("confirmCartRemoveBtn");

    if (confirmButton) {
        confirmButton.disabled = true;
        confirmButton.classList.add("opacity-60", "cursor-not-allowed");
    }

    try {
        const response = await fetch(form.action, {
            method: "POST",
            headers: {
                "X-Requested-With": "XMLHttpRequest"
            },
            body: new FormData(form)
        });

        if (!response.ok) {
            showCartToast("Có lỗi xảy ra khi xóa sản phẩm.", "error");
            return;
        }

        const data = await response.json();

        closeCartRemoveConfirm();

        showCartToast(data.message || "Đã xóa sản phẩm khỏi giỏ hàng.", data.type || "success");

        if (data.success) {
            removeCartRow(data.laptopId);
            updateCartBadge(data.cartCount);
            updateCartPageSummary(data.cartCount, data.cartTotal);

            if (parseInt(data.cartCount) <= 0) {
                showEmptyCartPage();
            }
        }
    } catch (error) {
        showCartToast("Không thể kết nối tới giỏ hàng.", "error");
    } finally {
        if (confirmButton) {
            confirmButton.disabled = false;
            confirmButton.classList.remove("opacity-60", "cursor-not-allowed");
        }

        pendingCartRemoveForm = null;
    }
}

function removeCartRow(laptopId) {
    const row = document.querySelector(`.cart-item-row[data-laptop-id="${laptopId}"]`);

    if (row) {
        row.style.opacity = "0";
        row.style.transform = "translateX(12px)";
        row.style.transition = "opacity .2s ease, transform .2s ease";

        setTimeout(function () {
            row.remove();
        }, 200);
    }
}

function updateCartPageSummary(cartCount, cartTotal) {
    const countElement = document.getElementById("cartPageItemCount");
    const subtotalElement = document.getElementById("cartSubtotalText");
    const totalElement = document.getElementById("cartTotalText");

    const count = parseInt(cartCount);
    const total = parseFloat(cartTotal || 0);

    if (countElement && !isNaN(count)) {
        countElement.textContent = count;
    }

    if (subtotalElement) {
        subtotalElement.textContent = formatVnd(total);
    }

    if (totalElement) {
        totalElement.textContent = formatVnd(total);
    }
}

function showEmptyCartPage() {
    const main = document.getElementById("cartPageMain");

    if (!main) {
        return;
    }

    main.innerHTML = `
        <div class="max-w-2xl mx-auto text-center py-20">
            <div class="bg-white border border-outline-variant rounded-xl p-20 shadow-[0px_4px_12px_rgba(0,0,0,0.05)]">

                <div class="w-32 h-32 rounded-full bg-surface-container-high flex items-center justify-center mx-auto mb-10">
                    <span class="material-symbols-outlined text-outline text-[64px]">
                        shopping_cart
                    </span>
                </div>

                <h1 class="text-[32px] font-semibold text-on-surface mb-3">
                    Giỏ hàng của bạn đang trống
                </h1>

                <p class="text-lg text-on-surface-variant mb-10">
                    Hãy thêm sản phẩm vào giỏ hàng để tiếp tục đặt hàng.
                </p>

                <a href="/Laptop/Index"
                   class="inline-flex items-center justify-center h-[48px] px-12 rounded bg-primary text-white font-medium hover:bg-primary-container transition-colors shadow-sm no-underline">
                    Tiếp tục mua sắm
                </a>
            </div>
        </div>
    `;
}



let pendingWishlistRemoveForm = null;

function initWishlistRemoveAjax() {
    document.addEventListener("submit", function (event) {
        const form = event.target;

        if (!(form instanceof HTMLFormElement)) {
            return;
        }

        const action = form.getAttribute("action") || "";

        const isWishlistRemoveForm =
            form.classList.contains("wishlist-remove-form") ||
            action.includes("/Wishlist/Remove");

        if (!isWishlistRemoveForm) {
            return;
        }

        event.preventDefault();

        openWishlistRemoveConfirm(form);
    });

    const confirmButton = document.getElementById("confirmWishlistRemoveBtn");

    if (confirmButton) {
        confirmButton.addEventListener("click", async function () {
            if (pendingWishlistRemoveForm) {
                await submitWishlistRemoveFormAjax(pendingWishlistRemoveForm);
            }
        });
    }
}

function openWishlistRemoveConfirm(form) {
    pendingWishlistRemoveForm = form;

    const modal = document.getElementById("wishlistRemoveConfirmModal");

    if (modal) {
        modal.classList.remove("hidden");
    }
}

function closeWishlistRemoveConfirm() {
    pendingWishlistRemoveForm = null;

    const modal = document.getElementById("wishlistRemoveConfirmModal");

    if (modal) {
        modal.classList.add("hidden");
    }
}

async function submitWishlistRemoveFormAjax(form) {
    const confirmButton = document.getElementById("confirmWishlistRemoveBtn");

    if (confirmButton) {
        confirmButton.disabled = true;
        confirmButton.classList.add("opacity-60", "cursor-not-allowed");
    }

    try {
        const response = await fetch(form.action, {
            method: "POST",
            headers: {
                "X-Requested-With": "XMLHttpRequest"
            },
            body: new FormData(form)
        });

        if (!response.ok) {
            showCartToast("Có lỗi xảy ra khi xóa sản phẩm yêu thích.", "error");
            return;
        }

        const data = await response.json();

        closeWishlistRemoveConfirm();

        showCartToast(data.message || "Đã xóa khỏi danh sách yêu thích.", data.type || "success");

        if (typeof data.wishlistCount !== "undefined") {
            updateWishlistBadge(data.wishlistCount);
        }

        if (data.success) {
            removeWishlistCard(data.wishlistId, data.laptopId);
            updateWishlistPageCount(data.wishlistCount);

            if (parseInt(data.wishlistCount) <= 0) {
                showEmptyWishlistPage();
            }
        }
    } catch (error) {
        showCartToast("Không thể kết nối tới danh sách yêu thích.", "error");
    } finally {
        if (confirmButton) {
            confirmButton.disabled = false;
            confirmButton.classList.remove("opacity-60", "cursor-not-allowed");
        }

        pendingWishlistRemoveForm = null;
    }
}

function removeWishlistCard(wishlistId, laptopId) {
    let card = null;

    if (wishlistId) {
        card = document.querySelector(`.wishlist-item-card[data-wishlist-id="${wishlistId}"]`);
    }

    if (!card && laptopId) {
        card = document.querySelector(`.wishlist-item-card[data-laptop-id="${laptopId}"]`);
    }

    if (card) {
        card.style.opacity = "0";
        card.style.transform = "translateY(10px)";
        card.style.transition = "opacity .2s ease, transform .2s ease";

        setTimeout(function () {
            card.remove();
        }, 200);
    }
}

function updateWishlistPageCount(wishlistCount) {
    const countElement = document.getElementById("wishlistItemCount");

    if (!countElement) {
        return;
    }

    const count = parseInt(wishlistCount);

    if (!isNaN(count)) {
        countElement.textContent = count;
    }
}

function showEmptyWishlistPage() {
    const main = document.getElementById("wishlistPageMain");

    if (!main) {
        return;
    }

    main.innerHTML = `
        <div class="w-full max-w-2xl mx-auto text-center">
            <div class="flex flex-col items-center justify-center bg-white rounded-xl border border-outline-variant p-20 shadow-[0px_4px_12px_rgba(0,0,0,0.05)]">

                <div class="w-32 h-32 rounded-full bg-surface-container-high flex items-center justify-center mb-12">
                    <span class="material-symbols-outlined text-outline text-[64px]">
                        favorite
                    </span>
                </div>

                <h2 class="text-[24px] font-semibold text-on-surface mb-3">
                    Danh sách yêu thích của bạn đang trống
                </h2>

                <p class="text-lg text-on-surface-variant mb-12">
                    Hãy khám phá các sản phẩm laptop tuyệt vời của chúng tôi
                </p>

                <a href="/Laptop/Index"
                   class="inline-flex items-center justify-center h-[48px] px-12 rounded bg-primary text-white font-medium hover:bg-primary-container transition-colors shadow-sm no-underline">
                    Tiếp tục mua sắm
                </a>
            </div>
        </div>
    `;
}


function initWishlistAjax() {
    document.addEventListener("submit", async function (event) {
        const form = event.target;

        if (!(form instanceof HTMLFormElement)) {
            return;
        }

        const action = form.getAttribute("action") || "";

        const isWishlistAddForm =
            form.classList.contains("wishlist-add-form") ||
            action.includes("/Wishlist/Add");

        if (!isWishlistAddForm) {
            return;
        }

        event.preventDefault();

        await submitWishlistAddFormAjax(form);
    });
}
function updateWishlistBadge(wishlistCount) {
    const badge = document.getElementById("wishlistCountBadge");

    if (!badge) {
        return;
    }

    const count = parseInt(wishlistCount);

    if (!isNaN(count) && count > 0) {
        badge.textContent = count;
        badge.classList.remove("hidden");
    } else {
        badge.textContent = "0";
        badge.classList.add("hidden");
    }
}

async function submitWishlistAddFormAjax(form) {
    const submitButton = form.querySelector("button[type='submit']");

    if (submitButton) {
        submitButton.disabled = true;
        submitButton.classList.add("opacity-60", "cursor-not-allowed");
    }

    try {
        const response = await fetch(form.action, {
            method: "POST",
            headers: {
                "X-Requested-With": "XMLHttpRequest"
            },
            body: new FormData(form)
        });


        if (response.redirected && response.url.includes("/Account/Login")) {
            showCartToast("Bạn cần đăng nhập để thêm sản phẩm yêu thích.", "info");
            setTimeout(function () {
                window.location.href = response.url;
            }, 900);
            return;
        }

        const contentType = response.headers.get("content-type") || "";

        if (!response.ok || !contentType.includes("application/json")) {
            showCartToast("Bạn cần đăng nhập để thêm sản phẩm yêu thích.", "info");
            return;
        }

        const data = await response.json();

        showCartToast(data.message || "Đã cập nhật danh sách yêu thích.", data.type || "success");

        if (typeof data.wishlistCount !== "undefined") {
            updateWishlistBadge(data.wishlistCount);
        }

        if (data.success) {
            markWishlistButtonActive(form);
        }
    } catch (error) {
        showCartToast("Không thể kết nối tới danh sách yêu thích.", "error");
    } finally {
        if (submitButton) {
            submitButton.disabled = false;
            submitButton.classList.remove("opacity-60", "cursor-not-allowed");
        }
    }
}

function markWishlistButtonActive(form) {
    const button = form.querySelector("button[type='submit']");
    const icon = button ? button.querySelector(".material-symbols-outlined") : null;

    if (!button) {
        return;
    }

    button.classList.add("text-error", "border-error");

    if (icon) {
        icon.style.fontVariationSettings = "'FILL' 1, 'wght' 400, 'GRAD' 0, 'opsz' 24";
    }
}



let pendingOrderCancelForm = null;

function initOrderCancelConfirm() {
    document.addEventListener("submit", function (event) {
        const form = event.target;

        if (!(form instanceof HTMLFormElement)) {
            return;
        }

        const action = form.getAttribute("action") || "";

        const isOrderCancelForm =
            form.classList.contains("order-cancel-form") ||
            action.includes("/Order/Cancel");

        if (!isOrderCancelForm) {
            return;
        }

        event.preventDefault();

        openOrderCancelConfirm(form);
    });

    const confirmButton = document.getElementById("confirmOrderCancelBtn");

    if (confirmButton) {
        confirmButton.addEventListener("click", function () {
            if (pendingOrderCancelForm) {
                pendingOrderCancelForm.submit();
            }
        });
    }
}

function openOrderCancelConfirm(form) {
    pendingOrderCancelForm = form;

    const modal = document.getElementById("orderCancelConfirmModal");

    if (modal) {
        modal.classList.remove("hidden");
        modal.classList.add("flex");
    }
}

function closeOrderCancelConfirm() {
    pendingOrderCancelForm = null;

    const modal = document.getElementById("orderCancelConfirmModal");

    if (modal) {
        modal.classList.add("hidden");
        modal.classList.remove("flex");
    }
}

document.addEventListener("DOMContentLoaded", function () {
    renderStoredAiChatUiHistory();
    scrollAiChatToBottomLater();

    initComparePopupState();
    initCompareAjax();
    initCompareClearConfirm();
    initCartAjax();
    initCartRemoveAjax();
    initWishlistRemoveAjax();
    initWishlistAjax();
    initOrderCancelConfirm();
});

window.addEventListener("pageshow", function () {
    scrollAiChatToBottomLater();
});