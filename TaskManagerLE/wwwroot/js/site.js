// site.js loads at the end of <body> (see _Layout), so the page's elements already exist when it
// runs. Each feature lives in its own setUpX() function, called at the bottom of this file. Every one
// returns early when its elements aren't on the page, so one page's missing markup never stops the rest.

// ---------- Saved settings ----------
// Storage can throw (blocked storage, private mode), so it must never break a feature: loading falls
// back to the default, and not saving just means the default next time.

// localStorage keeps a setting until the user clears it: the theme and the Projects grid/list choice.
function loadSetting(key) {
    try {
        return localStorage.getItem(key);
    } catch {
        return null;
    }
}

function saveSetting(key, value) {
    try {
        localStorage.setItem(key, value);
    } catch {
        // Not saving is fine: the user just gets the default next time.
    }
}

// sessionStorage, for the Projects, Tasks and Trash filters. They run in the browser, so a reload (e.g.
// after ticking a task's checkbox) would reset them. sessionStorage keeps them through reloads and Back
// in this tab, and forgets them when the tab closes, so a fresh visit starts unfiltered.
// The values are an object, stored as JSON.
function loadSavedFilters(key) {
    try {
        return JSON.parse(sessionStorage.getItem(key)) ?? {};
    } catch {
        return {};
    }
}

function saveFilters(key, values) {
    try {
        sessionStorage.setItem(key, JSON.stringify(values));
    } catch {
        // Not saving is fine: the filters just reset on the next reload.
    }
}

// Compares two names for "Sort by: Name" style ordering. sensitivity "base" ignores case and accents,
// so "apple" and "Apple" sort together instead of every capital coming first.
function compareText(a, b) {
    return a.localeCompare(b, undefined, { sensitivity: "base" });
}

// Reorders elements on the page with a compare function (the "Sort by" selects on Projects and Trash).
// Items with different parents (the Projects grid cards and list rows) are sorted within each parent.
// append() moves the existing elements, so anything before them, like a table's header row, stays first.
function sortInPlace(items, compare) {
    for (const parent of new Set(items.map(item => item.parentElement))) {
        parent.append(...items.filter(item => item.parentElement === parent).sort(compare));
    }
}

// The light/dark button in the header (_Layout).
function setUpThemeToggle() {
    const root = document.documentElement;
    const themeToggle = document.getElementById("theme-toggle");
    if (!themeToggle) return;

    const THEME_KEY = "theme";

    function setTheme(theme) {
        root.setAttribute("data-bs-theme", theme);
        themeToggle.setAttribute(
            "aria-label",
            `Switch to ${theme === "dark" ? "light" : "dark"} mode`
        );
    }

    // Only trust known values.
    setTheme(loadSetting(THEME_KEY) === "light" ? "light" : "dark");

    themeToggle.addEventListener("click", () => {
        const nextTheme =
            root.getAttribute("data-bs-theme") === "dark" ? "light" : "dark";

        setTheme(nextTheme);
        saveSetting(THEME_KEY, nextTheme);
    });
}

// The phone menu button in the header (_Layout). Under 760px the CSS hides .nav-links until it has
// .is-open; on wider screens the button is hidden and the class does nothing. aria-expanded tells screen
// readers whether the menu is open. A click outside the menu or Esc closes it, like the account menu.
function setUpNavMenu() {
    const button = document.querySelector("[data-nav-menu-toggle]");
    const links = document.getElementById("nav-links");
    if (!button || !links) return;

    function setOpen(open) {
        links.classList.toggle("is-open", open);
        button.setAttribute("aria-expanded", String(open));
    }

    button.addEventListener("click", () => setOpen(!links.classList.contains("is-open")));

    document.addEventListener("click", event => {
        if (!button.contains(event.target) && !links.contains(event.target)) setOpen(false);
    });

    document.addEventListener("keydown", event => {
        if (event.key !== "Escape" || !links.classList.contains("is-open")) return;
        setOpen(false);
        button.focus();
    });
}

// Projects page: the grid/list buttons. The inline script at the bottom of Project/Index applies the
// saved choice before the first paint; this keeps the buttons working and saves new choices.
function setUpProjectViewToggle() {
    const gridButton = document.getElementById("grid-view");
    const listButton = document.getElementById("list-view");
    const grid = document.getElementById("project-grid");
    const list = document.getElementById("project-list");
    if (!gridButton || !listButton || !grid || !list) return;

    const VIEW_KEY = "projectView"; // keep in sync with the inline script in Project/Index

    function setView(view) {
        const showGrid = view === "grid";

        grid.hidden = !showGrid;
        list.hidden = showGrid;

        // aria-pressed marks the chosen button; the CSS (.view-toggle-btn[aria-pressed="true"]) styles it.
        gridButton.setAttribute("aria-pressed", String(showGrid));
        listButton.setAttribute("aria-pressed", String(!showGrid));
    }

    // A click: show the view and remember it. Loading (below) only calls setView: the value is already saved.
    function chooseView(view) {
        setView(view);
        saveSetting(VIEW_KEY, view);
    }

    gridButton.addEventListener("click", () => chooseView("grid"));
    listButton.addEventListener("click", () => chooseView("list"));

    // Only trust known values.
    setView(loadSetting(VIEW_KEY) === "list" ? "list" : "grid");
}

// The create and edit modals for projects and tasks (<form data-fetch-form>).
function setUpModalForms() {
    document.querySelectorAll("form[data-fetch-form]").forEach(form => {
        form.addEventListener("submit", event => {
            event.preventDefault();
            submitModalForm(event.currentTarget);
        });

        // Ctrl+Enter (Cmd+Enter on a Mac) sends the form from any field. Plain Enter already does that in
        // a text input, but not in the Description box, where it adds a new line.
        // requestSubmit() acts like clicking the submit button, so the required-field check
        // (setUpRequiredFieldChecks) and the fetch above still run. form.submit() would skip both.
        form.addEventListener("keydown", event => {
            if (event.key !== "Enter" || !(event.ctrlKey || event.metaKey)) return;
            event.preventDefault();
            form.requestSubmit();
        });
    });

    // The server pre-fills its own "today" as a fallback (the pages that render the create
    // modals set DueDate). Replace it with the browser's date, since "today" depends on the
    // user's timezone. Built from local parts: toISOString() would give the UTC date instead.
    const now = new Date();
    const month = String(now.getMonth() + 1).padStart(2, "0");
    const day = String(now.getDate()).padStart(2, "0");
    const today = `${now.getFullYear()}-${month}-${day}`;
    document.querySelectorAll("form[data-create-form] [name='DueDate']").forEach(input => {
        // defaultValue (not just value) so form.reset() on modal close keeps the browser's date.
        input.defaultValue = today;
        input.value = today;
    });
}

// Small helpers inside the modal forms (<form data-fetch-form>):
//   <span data-char-count="Name">           "23 / 70" for the field with that name; its maxlength is the limit
//   <div class="select-dot" data-dot-value>  wraps a <select>; the value picks the dot colour (see site.css)
//   <span data-due-hint="DueDate">          "Today", "Tomorrow", "in 5 days" or "3 days ago"
// Each one updates while the user edits, and again after form.reset(): closing a modal resets its form
// (setUpRequiredFieldChecks), which changes the values without firing any input or change events.
function setUpModalFieldHelpers() {
    document.querySelectorAll("form[data-fetch-form]").forEach(form => {
        const updaters = [];

        form.querySelectorAll("[data-char-count]").forEach(counter => {
            const field = form.elements.namedItem(counter.dataset.charCount);
            if (!field) return;

            const update = () => {
                const length = field.value.length;
                counter.textContent = `${length} / ${field.maxLength}`;
                // Amber for the last 10%, so hitting the limit isn't a surprise.
                counter.classList.toggle("is-near-limit", length >= field.maxLength * 0.9);
            };
            field.addEventListener("input", update);
            updaters.push(update);
        });

        form.querySelectorAll(".select-dot").forEach(wrapper => {
            const select = wrapper.querySelector("select");
            const update = () => { wrapper.dataset.dotValue = select.value; };
            select.addEventListener("change", update);
            updaters.push(update);
        });

        form.querySelectorAll("[data-due-hint]").forEach(hint => {
            const input = form.elements.namedItem(hint.dataset.dueHint);
            if (!input) return;

            const update = () => { hint.textContent = describeDueDate(input.value); };
            input.addEventListener("input", update);
            updaters.push(update);
        });

        // The "reset" event fires just BEFORE the fields go back to their defaults, so wait one tick.
        form.addEventListener("reset", () => setTimeout(() => updaters.forEach(update => update()), 0));
        // Once now: the server can't know the browser's today, so the due hints start empty.
        updaters.forEach(update => update());
    });
}

// "2026-11-28" (a date input's value) as a distance from the browser's today: "in 5 days".
// Built from local date parts, like "today" in setUpModalForms: new Date("2026-11-28") would read it as UTC.
function describeDueDate(value) {
    if (!value) return "";

    const [year, month, day] = value.split("-").map(Number);
    const due = new Date(year, month - 1, day);
    const now = new Date();
    const today = new Date(now.getFullYear(), now.getMonth(), now.getDate());
    // Math.round, not a plain division: across a daylight-saving change a "day" is 23 or 25 hours.
    const days = Math.round((due - today) / 86_400_000);

    if (days === 0) return "Today";
    if (days === 1) return "Tomorrow";
    if (days === -1) return "Yesterday";
    return days > 0 ? `in ${days} days` : `${-days} days ago`;
}

// "Unsaved changes" in the footer of a <form data-track-changes> (the edit modals): shown as soon as a
// field is edited, cleared when the modal closes (its form is reset). A successful save reloads the page.
// "input" also fires for <select> and date fields, so one listener on the form covers every field.
function setUpUnsavedNotes() {
    document.querySelectorAll("form[data-track-changes]").forEach(form => {
        const note = form.querySelector("[data-unsaved-note]");
        if (!note) return;

        form.addEventListener("input", () => { note.textContent = "Unsaved changes"; });
        form.addEventListener("reset", () => { note.textContent = ""; });
    });
}

// ---------- Field errors ----------
// Shared by the instant required-field checks (setUpRequiredFieldChecks) and the server's 400 errors
// (submitModalForm), so both look the same. The message goes in the field's <span data-valmsg-for>,
// which asp-validation-for writes.

// Shows a field's error, or clears it when message is "". Returns false when the form has no
// message spot for that field, so the caller can show the message somewhere else.
function showFieldError(form, fieldName, message) {
    const hasError = Boolean(message);
    form.querySelector(`[name="${fieldName}"]`)?.classList.toggle("input-validation-error", hasError);

    const messageElement = form.querySelector(`[data-valmsg-for="${fieldName}"]`);
    if (!messageElement) return false;
    // textContent (not innerHTML) so a message can never inject markup.
    messageElement.textContent = message;
    messageElement.classList.toggle("field-validation-error", hasError);
    return true;
}

// Clears every error in the form, from the required-field checks and from the server alike.
function clearFieldErrors(form) {
    form.querySelectorAll(".input-validation-error")
        .forEach(input => input.classList.remove("input-validation-error"));
    form.querySelectorAll("[data-valmsg-for]").forEach(messageElement => {
        messageElement.textContent = "";
        messageElement.classList.remove("field-validation-error");
    });
}

// Sends a modal's form without leaving the page (Create and Update on ProjectController and
// TaskController). Success reloads the page the modal is on, so its filters and
// ?showArchived stay as they were. A 400 puts the server's errors under each field.
// A named function so the error toast's Retry button can call it again.
// FormData is read on each call, so a retry sends whatever is in the form now.
async function submitModalForm(form) {
    let response = null;
    try {
        response = await fetch(form.action, {
            method: "POST",
            body: new FormData(form),
            headers: { "X-Requested-With": "XMLHttpRequest" }
        });
    } catch {
        // fetch only throws when no response arrives at all (offline, server down).
        // Left as null, so it falls through to the error toast below.
    }

    if (response?.ok) {
        window.location.reload();
        return;
    }

    if (response?.status === 400) {
        const result = await response.json();
        // Start clean, so a field the user fixed since the last try loses its old message.
        clearFieldErrors(form);

        // Errors for a field with no message spot (e.g. the hidden Id) go in a toast instead,
        // so the user never gets a modal that silently won't save.
        const unshown = [];

        for (const [field, messages] of Object.entries(result.errors)) {
            if (!showFieldError(form, field, messages.join(" "))) unshown.push(...messages);
        }

        if (unshown.length > 0) {
            showToast({ kind: "error", title: "Changes not saved", message: unshown.join(" ") });
        }
        return;
    }

    // Anything else (404, 500, network failure): nothing was saved that we know of.
    showToast({
        kind: "error",
        title: "Could not save changes",
        message: `${form.dataset.notSaved} Check your connection and try again.`,
        actionLabel: "Retry",
        onAction: () => submitModalForm(form)
    });
}

// Styled confirmations (_ConfirmDialog), instead of submitting a form right away:
//   <form data-confirm-trash="Project name">       the "Move project to Trash?" dialog from _Layout
//   <form data-confirm-task-trash="Task name">     the "Move task to Trash?" dialog from _Layout
//   <form data-confirm-purge-project="Name">       the "Delete project forever?" dialog on the Trash page
//   <form data-confirm-purge-task="Name">          the "Delete task forever?" dialog on the Trash page
// The attribute's value fills every [data-confirm-name] in the dialog. Any of these forms can add
// data-trash-detail="..." for the grey text in the summary row.
//
// name: the dialog's IdPrefix (see _ConfirmDialog). Its element ids are "<name>-dialog", "-detail", "-ok"
// and "-cancel", and the forms it confirms carry data-<name>.
function setUpConfirmDialog(name) {
    const dialog = document.getElementById(`${name}-dialog`);
    if (!dialog) return;

    const formAttribute = `data-${name}`;
    // "confirm-task-trash" -> "confirmTaskTrash", the name dataset uses for data-confirm-task-trash.
    const datasetKey = name.replace(/-./g, match => match[1].toUpperCase());
    const nameElements = dialog.querySelectorAll("[data-confirm-name]");
    const detailElement = document.getElementById(`${name}-detail`);
    let pendingForm = null;

    // One delegated listener covers every matching form on the page.
    document.addEventListener("submit", event => {
        const form = event.target.closest?.(`form[${formAttribute}]`);
        if (!form) return;

        event.preventDefault();
        pendingForm = form;
        // textContent (not innerHTML) so an item name can never inject markup.
        nameElements.forEach(element => element.textContent = form.dataset[datasetKey]);
        detailElement.textContent = form.dataset.trashDetail ?? "";
        dialog.showModal();
    });

    document.getElementById(`${name}-ok`).addEventListener("click", () => {
        const form = pendingForm;
        pendingForm = null;
        dialog.close();
        // form.submit() skips the submit event, so this doesn't re-trigger the dialog.
        form?.submit();
    });

    document.getElementById(`${name}-cancel`).addEventListener("click", () => dialog.close());
    // Escape and clicking Cancel both end up here; forget the form either way.
    dialog.addEventListener("close", () => { pendingForm = null; });
}

// "Empty Trash" confirmation (Trash page only). The confirm button is disabled until the
// checkbox is ticked, so a stray click can't hard delete everything.
function setUpEmptyTrashDialog() {
    const openButton = document.getElementById("empty-trash-open");
    const dialog = document.getElementById("empty-trash-dialog");
    if (!openButton || !dialog) return;

    const check = document.getElementById("empty-trash-check");
    const okButton = document.getElementById("empty-trash-ok");

    // The counts in the dialog are written by the server (Trash/Index.cshtml), so opening is all that's left.
    openButton.addEventListener("click", () => dialog.showModal());

    check.addEventListener("change", () => { okButton.disabled = !check.checked; });

    // Reset on every close (Cancel, Escape, or confirm) so it always reopens locked.
    dialog.addEventListener("close", () => {
        check.checked = false;
        okButton.disabled = true;
    });

    document.getElementById("empty-trash-cancel").addEventListener("click", () => dialog.close());
    // No click handler for the confirm button: it is a submit button inside the dialog's form,
    // so the browser posts to TrashController.EmptyTrash once it is enabled.
}

// Click outside a popup to close it.
// - <details> menus (the account menu and each task's "..." menu): a click anywhere outside an open
//   menu closes it, and so does Esc. Opening a second menu counts as outside the first, so only one
//   stays open. querySelectorAll runs on each click, so it also covers menus added to the page later.
// - Modals (<dialog class="modal">): a click on the dark backdrop closes it, the same as Cancel or Esc.
//   Every modal already cleans up on "close" (form reset, pending form cleared), so nothing else changes.
function setUpClickOutsideToClose() {
    const openMenus = () => document.querySelectorAll(
        "details.user-menu[open], details.task-card-menu[open], details.filter-panel[open]");

    document.addEventListener("click", event => {
        openMenus().forEach(menu => {
            if (!menu.contains(event.target)) menu.open = false;
        });
    });

    document.addEventListener("keydown", event => {
        if (event.key !== "Escape") return;
        openMenus().forEach(menu => {
            menu.open = false;
            menu.querySelector("summary")?.focus();
        });
    });

    // A click on a modal's ::backdrop is reported with the <dialog> itself as the target. The x/y check
    // makes sure it really was outside the box, not on a gap between the dialog's children.
    function isOnBackdrop(event) {
        const dialog = event.target;
        if (!(dialog instanceof HTMLDialogElement) || !dialog.matches("dialog.modal[open]")) return false;

        const box = dialog.getBoundingClientRect();
        return event.clientX < box.left || event.clientX > box.right ||
               event.clientY < box.top || event.clientY > box.bottom;
    }

    // Only close when the press also started on the backdrop. Otherwise selecting text in an input
    // and letting go of the mouse outside the box would close the modal and lose what was typed.
    let pressStartedOnBackdrop = false;
    document.addEventListener("pointerdown", event => { pressStartedOnBackdrop = isOnBackdrop(event); });
    document.addEventListener("click", event => {
        if (pressStartedOnBackdrop && isOnBackdrop(event)) event.target.close();
        pressStartedOnBackdrop = false;
    });
}

// The "..." menus inside a sideways scroller: each row on the Tasks page and each card on the project
// board (Project/Detail). Both sit in a .data-scroll (overflow-x: auto), and a scroll container clips in
// both directions, so the menu of the last row or the bottom card was cut off. While open, the panel is
// position: fixed, placed from the button's position on screen, which takes it out of the clipping.
// A fixed panel wouldn't move with the page, so scrolling or resizing closes the menu instead.
// The project header's own "..." menu isn't in a .data-scroll, so it keeps its normal position.
function setUpRowMenus() {
    const menus = document.querySelectorAll(".data-scroll details.task-card-menu");
    if (menus.length === 0) return;

    const GAP = 4; // px between the button and the panel, same as the CSS (top: calc(100% + 4px))

    function place(menu, panel) {
        const button = menu.querySelector("summary").getBoundingClientRect();
        panel.style.position = "fixed";
        // clientWidth (not innerWidth) leaves out the scrollbar, which is what `right` is measured from.
        panel.style.right = `${document.documentElement.clientWidth - button.right}px`;

        // Below the button, or above it when there isn't room below (e.g. the last row on screen).
        const fitsBelow = button.bottom + GAP + panel.offsetHeight <= window.innerHeight;
        panel.style.top = fitsBelow
            ? `${button.bottom + GAP}px`
            : `${button.top - GAP - panel.offsetHeight}px`;
    }

    menus.forEach(menu => {
        const panel = menu.querySelector(".task-card-menu-panel");
        menu.addEventListener("toggle", () => {
            if (menu.open) place(menu, panel);
            else panel.removeAttribute("style"); // back to the CSS position for next time
        });
    });

    // Capture (the `true`) so scrolling inside the table, which doesn't bubble, also counts.
    const closeAll = () => menus.forEach(menu => { menu.open = false; });
    window.addEventListener("scroll", closeAll, true);
    window.addEventListener("resize", closeAll);
}

// ---------- Toasts ----------
// showToast({ kind, title, message, actionLabel, onAction })
//   kind:        "success" (green), "info" (blue) or "error" (rose)
//   actionLabel: optional button text, e.g. "Undo" or "Retry"; onAction runs when it is clicked.
// How long a toast stays: 5 seconds, 8 when it has an action (Undo needs time to react), and errors
// stay until dismissed so a Retry can't vanish. The bar along the bottom shows the time left, and the
// countdown pauses while the toast is hovered or focused. At most 3 are shown; a 4th pushes out the oldest.
const MAX_TOASTS = 3;
const TOAST_DURATION_MS = 5000;
const TOAST_WITH_ACTION_DURATION_MS = 8000;

const TOAST_ICONS = {
    success: '<path d="M5 12l5 5 9-10"></path>',
    info: '<circle cx="12" cy="12" r="9"></circle><path d="M12 11v5M12 8h.01"></path>',
    error: '<path d="M12 8v5M12 16h.01"></path><circle cx="12" cy="12" r="9"></circle>'
};

function toastDuration(kind, hasAction) {
    if (kind === "error") return null; // stays until dismissed
    return hasAction ? TOAST_WITH_ACTION_DURATION_MS : TOAST_DURATION_MS;
}

function showToast({ kind = "success", title, message, actionLabel, onAction }) {
    const container = document.getElementById("toasts");
    if (!container) return;

    // A modal <dialog> (opened with showModal) sits above everything and makes the rest of the
    // page unclickable, so toasts outside it would be hidden behind its backdrop. Put the stack
    // inside the open modal instead; position: fixed keeps it in the screen corner.
    (document.querySelector("dialog:modal") ?? document.body).append(container);

    while (container.children.length >= MAX_TOASTS) {
        container.firstElementChild.remove();
    }

    const toast = document.createElement("div");
    toast.className = `toast toast-${kind}`;
    // Errors interrupt the screen reader; the others wait politely (aria-live on the container).
    if (kind === "error") toast.setAttribute("role", "alert");

    // Only fixed markup goes through innerHTML; title/message are set with textContent below
    // so an item name can never inject markup.
    toast.innerHTML = `
        <span class="toast-icon" aria-hidden="true">
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5"
                 stroke-linecap="round" stroke-linejoin="round">${TOAST_ICONS[kind] ?? TOAST_ICONS.success}</svg>
        </span>
        <div class="toast-body">
            <p class="toast-title"></p>
            <p class="muted small toast-message"></p>
        </div>
        <button type="button" class="btn toast-action"></button>
        <button type="button" class="icon-btn borderless toast-close" aria-label="Dismiss notification">
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"
                 stroke-linecap="round" aria-hidden="true"><path d="M6 6l12 12M18 6L6 18"></path></svg>
        </button>
        <span class="toast-bar" aria-hidden="true"></span>`;

    toast.querySelector(".toast-title").textContent = title;

    const messageElement = toast.querySelector(".toast-message");
    if (message) messageElement.textContent = message;
    else messageElement.remove();

    const hasAction = Boolean(actionLabel && onAction);
    const actionButton = toast.querySelector(".toast-action");
    if (hasAction) {
        actionButton.textContent = actionLabel;
        actionButton.addEventListener("click", () => {
            dismiss();
            onAction();
        });
    } else {
        actionButton.remove();
    }

    toast.querySelector(".toast-close").addEventListener("click", dismiss);

    const duration = toastDuration(kind, hasAction);
    const bar = toast.querySelector(".toast-bar");
    let timer;

    if (duration === null) {
        bar.remove();
    } else {
        // The bar is a CSS animation of the same length; the CSS pauses it on :hover and :focus-within,
        // the same moments the timer below pauses, so the two stay in step.
        bar.style.animationDuration = `${duration}ms`;

        // Pause while the user is reading or about to click, so the toast can't vanish under the cursor.
        // The timer keeps what's left (not a fresh 5 seconds) so it matches the bar when it resumes.
        // Hover and focus are tracked apart: tabbing out while the mouse is still on the toast keeps it paused.
        let remaining = duration;
        let startedAt = 0;
        let hovered = false;
        let focused = false;

        const updateTimer = () => {
            const shouldRun = !hovered && !focused;
            if (shouldRun && timer === undefined) {
                startedAt = Date.now();
                timer = setTimeout(dismiss, remaining);
            } else if (!shouldRun && timer !== undefined) {
                clearTimeout(timer);
                timer = undefined;
                remaining -= Date.now() - startedAt;
            }
        };

        toast.addEventListener("mouseenter", () => { hovered = true; updateTimer(); });
        toast.addEventListener("mouseleave", () => { hovered = false; updateTimer(); });
        toast.addEventListener("focusin", () => { focused = true; updateTimer(); });
        // Moving focus from Undo to the close button fires focusout then focusin; relatedTarget is where
        // focus went, so only count it as leaving when that's outside the toast.
        toast.addEventListener("focusout", event => {
            focused = toast.contains(event.relatedTarget);
            updateTimer();
        });

        updateTimer();
    }

    function dismiss() {
        clearTimeout(timer);
        toast.remove();
    }

    container.append(toast);
}

// showToast moves the toast stack into an open modal. When a dialog closes, move it back to the page
// so open toasts don't disappear with the dialog. "close" doesn't bubble, so listen in the capture
// phase (the `true`).
function setUpToastStack() {
    document.addEventListener("close", () => {
        const container = document.getElementById("toasts");
        if (container && container.parentElement !== document.body) document.body.append(container);
    }, true);
}

// The toasts (a list) the server set before redirecting (see ToastExtensions and _Layout).
function showServerToasts() {
    const data = document.getElementById("server-toasts");
    if (!data) return;

    for (const { actionUrl, ...toast } of JSON.parse(data.textContent)) {
        if (actionUrl) {
            // A POST, not a link, because the action changes data (e.g. Undo restores an item).
            const form = document.getElementById("server-toast-form");
            toast.onAction = () => {
                form.action = actionUrl;
                form.submit();
            };
        }

        showToast(toast);
    }
}

// Instant "this field is required" messages for a <form data-check-required>, without a page reload.
// asp-for already writes the [Required] message into each input's data-val-required attribute,
// so the text stays in one place (the view model). The server still validates: this is only a shortcut.
// Every form with fields the user types in pairs data-check-required with novalidate, which turns off the
// browser's own popups (e.g. for type="email") so these messages are the only ones shown.
function setUpRequiredFieldChecks() {
    for (const form of document.querySelectorAll("form[data-check-required]")) {
        // Hidden inputs are skipped: the user can't fill them in, so a message for one would never show
        // (e.g. Code and Email on ResetPassword). The server reports those.
        const inputs = form.querySelectorAll("[data-val-required]:not([type='hidden'])");

        // Capture phase (the `true`) so this runs before any other submit listener on the form,
        // such as the fetch-based one on the create forms. stopImmediatePropagation then
        // keeps those from sending a form we already know is incomplete.
        form.addEventListener("submit", event => {
            const emptyInputs = [...inputs].filter(input => input.value.trim() === "");
            if (emptyInputs.length === 0) return;

            event.preventDefault();
            event.stopImmediatePropagation();
            emptyInputs.forEach(input => showFieldError(form, input.name, input.dataset.valRequired));
            emptyInputs[0].focus();
        }, true);

        // Clear a field's message as soon as the user starts fixing it.
        inputs.forEach(input => input.addEventListener("input", () => showFieldError(form, input.name, "")));

        // A modal keeps its errors and typed text in the page while it is closed, so clean up on close
        // (Cancel, the X button and Esc all fire "close"). Otherwise they show up again next time it opens.
        // reset() puts each field back to the value the server rendered: empty/defaults for a create
        // form, the saved values for an edit form.
        // clearFieldErrors covers every message in the form, not just the required ones, so errors the
        // server sent back (see submitModalForm) go away too.
        form.closest("dialog")?.addEventListener("close", () => {
            form.reset();
            clearFieldErrors(form);
        });
    }
}

// The same rules as options.Password in Program.cs: keep the two in step. Identity's PasswordValidator
// only counts plain ASCII (its IsUpper is c >= 'A' && c <= 'Z', and the same for a-z and 0-9), so "É" or
// "Я" is not an uppercase letter to the server. These use the same ranges, so the checklist never ticks a
// rule the server then rejects. length counts UTF-16 units, like .NET's string.Length.
const PASSWORD_RULES = {
    length: value => value.length >= 8,
    upper: value => /[A-Z]/.test(value),
    lower: value => /[a-z]/.test(value),
    digit: value => /[0-9]/.test(value)
};

// Password boxes on the account pages. Each attribute's value is the password input's id:
//   <button data-password-toggle="Password">       show/hide button (_PasswordToggle)
//   <p data-caps-warning-for="Password" hidden>    "Caps Lock is on" while typing in that box (Login)
//   <div data-password-rules-for="Password">       the rules checklist (_PasswordRules), ticked off while typing
//   <div data-password-match="Password" data-password-confirm="ConfirmPassword">
//                                                  holds the [data-match-ok] / [data-match-not-yet] notes
// The server still checks everything; these only give feedback sooner.
function setUpPasswordFields() {
    document.querySelectorAll("[data-password-toggle]").forEach(button => {
        const input = document.getElementById(button.dataset.passwordToggle);
        if (!input) return;

        // Hidden in the markup, so the button never shows on a page where this script didn't run.
        button.hidden = false;
        button.addEventListener("click", () => {
            const show = input.type === "password";
            input.type = show ? "text" : "password";
            button.setAttribute("aria-pressed", String(show));
        });

        // Back to dots before sending, so password managers still see a password box when they offer to save it.
        input.form?.addEventListener("submit", () => {
            input.type = "password";
            button.setAttribute("aria-pressed", "false");
        });
    });

    document.querySelectorAll("[data-caps-warning-for]").forEach(warning => {
        const input = document.getElementById(warning.dataset.capsWarningFor);
        if (!input) return;

        // getModifierState is only on key events, so check on every key in the box. keyup as well as
        // keydown, because pressing Caps Lock itself changes the answer.
        const update = event => { warning.hidden = !event.getModifierState?.("CapsLock"); };
        input.addEventListener("keydown", update);
        input.addEventListener("keyup", update);
        input.addEventListener("blur", () => { warning.hidden = true; });
    });

    document.querySelectorAll("[data-password-rules-for]").forEach(list => {
        const input = document.getElementById(list.dataset.passwordRulesFor);
        if (!input) return;

        const update = () => {
            list.querySelectorAll("[data-password-rule]").forEach(item => {
                const met = PASSWORD_RULES[item.dataset.passwordRule]?.(input.value) ?? false;
                item.classList.toggle("is-met", met);
                // Screen readers can't see the colour or icon change, so say it in (hidden) words.
                item.querySelector("[data-rule-state]").textContent = met ? " (done)" : " (not yet)";
            });
        };
        input.addEventListener("input", update);
        update(); // the browser may have kept what was typed (e.g. after Back)
    });

    document.querySelectorAll("[data-password-match]").forEach(note => {
        const password = document.getElementById(note.dataset.passwordMatch);
        const confirm = document.getElementById(note.dataset.passwordConfirm);
        const ok = note.querySelector("[data-match-ok]");
        const notYet = note.querySelector("[data-match-not-yet]");
        if (!password || !confirm || !ok || !notYet) return;

        // Nothing until the user types in the confirm box; a neutral "not yet" (not a red error) while
        // the two differ, since they are usually just halfway through typing.
        const update = () => {
            const typed = confirm.value !== "";
            const same = confirm.value === password.value;
            ok.hidden = !(typed && same);
            notYet.hidden = !(typed && !same);
        };
        password.addEventListener("input", update);
        confirm.addEventListener("input", update);
        update();
    });
}

// Opening and closing modals, with data attributes instead of inline onclick:
//   <button data-open-modal="create-task-modal">  opens the <dialog> with that id
//   <button data-close-modal>                      closes the <dialog> it sits in (Cancel and the X, see _ModalCloseButton)
// One delegated listener (same idea as setUpConfirmDialog) covers every button on the page.
function setUpModalButtons() {
    document.addEventListener("click", event => {
        const openButton = event.target.closest?.("[data-open-modal]");
        if (openButton) {
            document.getElementById(openButton.dataset.openModal)?.showModal();
            return;
        }

        event.target.closest?.("[data-close-modal]")?.closest("dialog")?.close();
    });
}

// <input data-submit-on-change> sends its form as soon as it changes (a task's done checkbox,
// "Include archived projects"), instead of an inline onchange. One delegated listener covers them all.
// requestSubmit() fires the submit event like a real button press, so the other submit listeners
// (the confirm dialogs, data-check-required) still get their say; they only act on forms that carry
// their own attribute.
function setUpSubmitOnChange() {
    document.addEventListener("change", event => {
        // closest("form") also works if the attribute ends up on the <form> itself.
        const form = event.target.closest?.("[data-submit-on-change]")?.closest("form");
        form?.requestSubmit();
    });
}

// <button data-history-back> goes back one page, like the browser's Back button (the error page's
// "Go back"), instead of an inline onclick.
function setUpHistoryBack() {
    document.addEventListener("click", event => {
        if (event.target.closest?.("[data-history-back]")) history.back();
    });
}

// <button data-copy="text"> copies that text to the clipboard (the 500 page's error reference). Its
// <span data-copy-label> reads "Copied" for 2 seconds, then "Copy" again. navigator.clipboard only
// works on HTTPS or localhost; if it fails, the label says so and the text can still be selected by hand.
function setUpCopyButtons() {
    document.addEventListener("click", async event => {
        const button = event.target.closest?.("[data-copy]");
        if (!button) return;

        const label = button.querySelector("[data-copy-label]");
        let copied = true;
        try {
            await navigator.clipboard.writeText(button.dataset.copy);
        } catch {
            copied = false;
        }

        label.textContent = copied ? "Copied" : "Couldn’t copy";
        button.classList.toggle("is-copied", copied);

        // A second click restarts the 2 seconds instead of stacking timers.
        clearTimeout(button.copyResetTimer);
        button.copyResetTimer = setTimeout(() => {
            label.textContent = "Copy";
            button.classList.remove("is-copied");
        }, 2000);
    });
}

// A board lane's "+ Add task" button (<button data-add-task-status="1">) opens the create-task modal
// with Status already set to that lane's status. The number is the TaskStatus enum value, which is
// also what the Status <select> options use. The header's "New task" button has no attribute, so it
// opens the modal with the default status (closing the modal resets the form, see setUpRequiredFieldChecks).
function setUpAddTaskButtons() {
    const modal = document.getElementById("create-task-modal");
    const statusSelect = modal?.querySelector("[name='Status']");
    if (!modal || !statusSelect) return;

    document.querySelectorAll("[data-add-task-status]").forEach(button => {
        button.addEventListener("click", () => {
            statusSelect.value = button.dataset.addTaskStatus;
            // Setting .value in code fires no event, so send "change" for the status dot (setUpModalFieldHelpers).
            statusSelect.dispatchEvent(new Event("change"));
            modal.showModal();
        });
    });
}

// ---------- Filters (Projects, Tasks and Trash) ----------
// Each page saves its filter values (saveFilters, at the top of this file) and puts them back on load.

// Only restore values the control still offers (e.g. a project that was since deleted is skipped),
// otherwise a <select> would end up blank.
function restoreControl(control, value) {
    if (typeof value !== "string") return;
    if (control instanceof HTMLSelectElement && ![...control.options].some(option => option.value === value)) return;
    control.value = value;
}

// Small helpers for the Filters panels (Tasks and Projects pages). The panel's checkboxes and
// radio buttons are the filter state, so these just read and set them.
const checkedValues = boxes => boxes.filter(box => box.checked).map(box => box.value);
const checkedLabels = boxes => boxes.filter(box => box.checked).map(box => box.closest("label").textContent.trim());
const setChecked = (boxes, values) => boxes.forEach(box => { box.checked = values.includes(box.value); });
const sameValues = (a, b) => a.length === b.length && a.every(value => b.includes(value));

// One removable chip ("Status: Done ×") for the filter row. filter = { name, value }; onRemove runs on ×.
// createElement + textContent (not innerHTML), so a project name can never be read as HTML.
function makeFilterChip(filter, onRemove) {
    const chip = document.createElement("span");
    chip.className = "filter-chip";

    const name = document.createElement("span");
    name.className = "muted";
    name.textContent = `${filter.name}:`;

    const remove = document.createElement("button");
    remove.type = "button";
    remove.className = "filter-chip-remove";
    remove.setAttribute("aria-label", `Remove ${filter.name} filter`);
    remove.textContent = "×";
    remove.addEventListener("click", onRemove);

    chip.append(name, ` ${filter.value}`, remove);
    return chip;
}

// A count with its noun: "1 task", "3 tasks", "0 tasks". Every noun used here (task, project, item,
// filter) only needs an "s"; one that doesn't, like "category", would need its own wording.
function pluralize(count, noun) {
    return `${count} ${noun}${count === 1 ? "" : "s"}`;
}

// After a filter change on Projects, Tasks or Trash: writes "Showing X of Y <noun>s", shows the
// _NoResults box when nothing is left, and hides resultsElement (a table) if one is given.
// searchText (as typed) and filterCount say what is narrowing the list, for the box's wording.
// Returns how many items are shown.
function showResultCount({ items, noun, summary, noResults, resultsElement = null, searchText = "", filterCount = 0 }) {
    const shown = items.filter(item => !item.hidden).length;
    if (resultsElement) resultsElement.hidden = shown === 0;
    noResults.hidden = shown > 0;
    summary.textContent = `Showing ${shown} of ${pluralize(items.length, noun)}`;
    if (shown === 0) describeNoResults(noResults, { noun, total: items.length, searchText, filterCount });
    return shown;
}

// Fills in the _NoResults box so it says what is hiding everything:
//   title:   No tasks match "quarterly"            (with a search; otherwise the page's own title)
//   summary: Your search and 2 filters are hiding all 24 tasks.
//   button:  Clear search and filters / Clear search / Clear filters
// textContent (not innerHTML), so a search like <b> is shown as typed, never read as HTML.
function describeNoResults(noResults, { noun, total, searchText, filterCount }) {
    const title = noResults.querySelector("[data-no-results-title]");
    const summary = noResults.querySelector("[data-no-results-summary]");
    const clearButton = noResults.querySelector("[data-no-results-clear]");
    if (!title || !summary || !clearButton) return;

    const hasSearch = searchText !== "";
    const hasFilters = filterCount > 0;
    const filters = pluralize(filterCount, "filter");
    const everything = total === 1 ? `your only ${noun}` : `all ${total} ${noun}s`;

    title.textContent = hasSearch ? `No ${noun}s match “${searchText}”` : title.dataset.defaultTitle;

    if (hasSearch && hasFilters) {
        summary.textContent = `Your search and ${filters} are hiding ${everything}.`;
        clearButton.textContent = "Clear search and filters";
    } else if (hasSearch) {
        summary.textContent = `Your search is hiding ${everything}.`;
        clearButton.textContent = "Clear search";
    } else if (hasFilters) {
        summary.textContent = `${filters} ${filterCount === 1 ? "is" : "are"} hiding ${everything}.`;
        clearButton.textContent = "Clear filters";
    } else {
        // Nothing changed from the default view, which can still be empty (e.g. every task is done and the
        // default shows open ones). There's no count worth stating, so only the page's own message shows.
        summary.textContent = "";
        clearButton.textContent = "Clear filters";
    }
}

// The Due filter on the Projects and Tasks pages. "group" is the server's lowercase DueGroup
// (overdue / today / thisweek / later / finished), so both pages use the server's one rule.
// "due" is the chosen radio value. "finished" only matches "any": a done item is never overdue or due soon.
function matchesDueGroup(group, due) {
    if (due === "any") return true;
    if (due === "week") return group === "today" || group === "thisweek";
    return group === due;
}

// The filters shared by the Projects and Tasks pages: quick views, search box, the Filters panel
// (Status / Due, plus any optional checkbox groups), the removable chips, "Clear all", the
// "Showing X of Y" line, and the Sort by / Group by select. setUpProjectFilters and setUpTaskFilters
// below only add what differs between the two pages.
//
// The markup uses the page's prefix ("project" or "task") for everything that belongs to that page:
//   data-<prefix>-view                    a quick view button (data-view-statuses / data-view-due = its preset,
//                                         data-view-key = its name in ?view= links)
//   data-<prefix>-status-option           a Status checkbox
//   data-<prefix>-due-option              a Due radio button
//   data-<prefix>-search                  the search box
//   data-<prefix>-clear-filters           Reset, Clear all and the no-results Clear filters button
//   id="<prefix>-no-results"              the _NoResults box
// and on each item:
//   data-<prefix>-item="<status>"         lowercase status: what the Status checkboxes match
//   data-<prefix>-due="<group>"           lowercase DueGroup: what the Due options match (matchesDueGroup)
//   data-<prefix>-text="<name> <description>"   what the search box looks at
// The panel's checkboxes and radio buttons ARE the filter state. Quick views just tick a preset set of
// them, so a quick view and the panel can never disagree.
//
// options:
//   prefix          "project" or "task" (see above)
//   noun            "project" or "task", for "Showing 3 of 5 projects" and "Show 3 projects"
//   items           every element to filter
//   countedItems    the ones to count (defaults to items)
//   optionalGroups  extra checkbox groups where none ticked means "any":
//                   [{ name: "Priority", boxes, itemKey: "taskPriority", savedKey: "priorities" }]
//                   itemKey is the dataset key on each item the box values are compared with.
//   orderSelect     the Sort by / Group by <select>
//   applyOrder      reorders the items for orderSelect.value; runs after every filter change
//   resultsElement  optional: hidden when nothing matches (the Tasks table)
//   serverFilters   optional: how many filters the server drew itself (the archived chip on Tasks)
function setUpFilters({
    prefix, noun, items, countedItems = items, optionalGroups = [],
    orderSelect, applyOrder, resultsElement = null, serverFilters = 0
}) {
    const panel = document.querySelector("details.filter-panel");
    const searchBox = document.querySelector(`[data-${prefix}-search]`);
    const noResults = document.getElementById(`${prefix}-no-results`);
    const chipList = document.querySelector("[data-filter-chips]");
    if (!panel || !searchBox || !noResults || !chipList || !orderSelect) return;

    const viewButtons = [...document.querySelectorAll(`[data-${prefix}-view]`)];
    const statusBoxes = [...document.querySelectorAll(`[data-${prefix}-status-option]`)];
    const dueRadios = [...document.querySelectorAll(`[data-${prefix}-due-option]`)];
    const clearButtons = document.querySelectorAll(`[data-${prefix}-clear-filters]`);
    const clearAllButton = document.querySelector("[data-clear-all]");
    const closeButton = document.querySelector("[data-close-filters]");
    const filterCount = document.querySelector("[data-filter-count]");
    const shownSummary = document.querySelector("[data-shown-summary]");

    // "project" -> dataset.projectItem, dataset.projectDue, dataset.projectText.
    const statusKey = `${prefix}Item`;
    const dueKey = `${prefix}Due`;
    const textKey = `${prefix}Text`;
    const FILTERS_KEY = `${prefix}Filters`;

    // The statuses the server ticked (the open ones): the default view, and what Clear all goes back to.
    // Read from the markup so the list lives in one place (the page's Index.cshtml).
    const defaultStatuses = statusBoxes.filter(box => box.defaultChecked).map(box => box.value);
    const dueValue = () => dueRadios.find(radio => radio.checked)?.value ?? "any";
    const setDue = value => dueRadios.forEach(radio => { radio.checked = radio.value === value; });
    const clearOptionalGroups = () => optionalGroups.forEach(group => setChecked(group.boxes, []));

    // A chip for every filter that differs from the default, each knowing how to undo itself.
    function activeFilters() {
        const filters = [];
        if (!sameValues(checkedValues(statusBoxes), defaultStatuses)) {
            filters.push({
                name: "Status",
                value: checkedLabels(statusBoxes).join(", ") || "None",
                reset: () => setChecked(statusBoxes, defaultStatuses)
            });
        }
        if (dueValue() !== "any") {
            filters.push({ name: "Due", value: checkedLabels(dueRadios).join(""), reset: () => setDue("any") });
        }
        for (const group of optionalGroups) {
            if (checkedValues(group.boxes).length > 0) {
                filters.push({
                    name: group.name,
                    value: checkedLabels(group.boxes).join(", "),
                    reset: () => setChecked(group.boxes, [])
                });
            }
        }
        return filters;
    }

    function renderChips(filters) {
        chipList.replaceChildren(...filters.map(filter => makeFilterChip(filter, () => {
            filter.reset();
            applyFilters();
            // The chip (and the focused button) is gone now, so put focus somewhere sensible.
            panel.querySelector("summary").focus();
        })));

        clearAllButton.hidden = filters.length === 0;
        const total = filters.length + serverFilters;
        filterCount.textContent = String(total);
        filterCount.hidden = total === 0;
    }

    // A quick view is highlighted only when the panel holds exactly its preset. Like the Trash tabs,
    // aria-pressed is the only marker: the CSS (.view-tab[aria-pressed="true"]) draws the underline from it.
    function highlightQuickView() {
        const statuses = checkedValues(statusBoxes);
        const noOptionalFilters = optionalGroups.every(group => checkedValues(group.boxes).length === 0);
        viewButtons.forEach(button => {
            const isActive = noOptionalFilters &&
                dueValue() === button.dataset.viewDue &&
                sameValues(statuses, button.dataset.viewStatuses.split(","));
            button.setAttribute("aria-pressed", String(isActive));
        });
    }

    // Status, Due and the search: what both the filter below and the quick-view counts check.
    const matchesStatusDueAndSearch = (item, statuses, due, searchText) =>
        statuses.includes(item.dataset[statusKey]) &&
        matchesDueGroup(item.dataset[dueKey], due) &&
        item.dataset[textKey].toLowerCase().includes(searchText);

    // Each tab counts what it would show with the current search, like the Trash tabs (setUpTrashFilters).
    // A quick view clears the optional groups (selectQuickView), so those don't count here. With no search
    // this gives the same numbers the server wrote into the tabs.
    function updateQuickViewCounts(searchText) {
        viewButtons.forEach(button => {
            const statuses = button.dataset.viewStatuses.split(",");
            const count = countedItems.filter(item =>
                matchesStatusDueAndSearch(item, statuses, button.dataset.viewDue, searchText)).length;
            button.querySelector(".view-tab-count").textContent = String(count);
        });
    }

    function applyFilters() {
        const statuses = checkedValues(statusBoxes);
        const due = dueValue();
        const searchText = searchBox.value.trim().toLowerCase();
        const optionalValues = optionalGroups.map(group => checkedValues(group.boxes));

        items.forEach(item => {
            item.hidden = !(
                matchesStatusDueAndSearch(item, statuses, due, searchText) &&
                // None ticked = any.
                optionalGroups.every((group, i) =>
                    optionalValues[i].length === 0 || optionalValues[i].includes(item.dataset[group.itemKey])));
        });

        applyOrder(orderSelect.value);
        highlightQuickView();
        updateQuickViewCounts(searchText);
        const filters = activeFilters();
        renderChips(filters);

        const shown = showResultCount({
            items: countedItems, noun, summary: shownSummary, noResults, resultsElement,
            searchText: searchBox.value.trim(),
            filterCount: filters.length + serverFilters
        });
        closeButton.textContent = `Show ${pluralize(shown, noun)}`;

        const saved = { statuses, due, order: orderSelect.value, search: searchBox.value };
        optionalGroups.forEach((group, i) => { saved[group.savedKey] = optionalValues[i]; });
        saveFilters(FILTERS_KEY, saved);
    }

    // Ticks a quick view's preset in the panel. Used by the tab clicks and by ?view= links (below).
    function selectQuickView(button) {
        setChecked(statusBoxes, button.dataset.viewStatuses.split(","));
        clearOptionalGroups();
        setDue(button.dataset.viewDue);
    }

    viewButtons.forEach(button => {
        button.addEventListener("click", () => {
            selectQuickView(button);
            applyFilters();
        });
    });

    // One listener for every checkbox and radio button in the panel ("change" bubbles up).
    // On Tasks the archived checkbox also lands here, but it reloads the page right after, so that's harmless.
    panel.addEventListener("change", applyFilters);
    orderSelect.addEventListener("change", applyFilters);
    searchBox.addEventListener("input", applyFilters);

    closeButton.addEventListener("click", () => {
        panel.open = false;
        panel.querySelector("summary").focus();
    });

    // Back to the default view. Sort by / Group by is a view choice, not a filter, so it stays.
    // (On Tasks, archived projects aren't touched either: that one reloads the page and has its own chip.)
    clearButtons.forEach(button => {
        button.addEventListener("click", () => {
            setChecked(statusBoxes, defaultStatuses);
            clearOptionalGroups();
            setDue("any");
            searchBox.value = "";
            applyFilters();
        });
    });

    // Put back what was chosen before a reload (see loadSavedFilters). The Array checks skip values
    // saved by the old filter bar, which stored single strings. Values that no longer exist (e.g. the
    // id of a since-deleted project) simply match no checkbox.
    const saved = loadSavedFilters(FILTERS_KEY);
    if (Array.isArray(saved.statuses)) setChecked(statusBoxes, saved.statuses);
    for (const group of optionalGroups) {
        if (Array.isArray(saved[group.savedKey])) setChecked(group.boxes, saved[group.savedKey]);
    }
    if (dueRadios.some(radio => radio.value === saved.due)) setDue(saved.due);
    restoreControl(orderSelect, saved.order);
    restoreControl(searchBox, saved.search);

    // A link can open the page on one quick view: ?view=<its data-view-key>, e.g. the dashboard's
    // "Overdue tasks" card links to /Task?view=overdue. That wins over the saved filters (the user just
    // asked for that view) and clears the search, which could otherwise hide the very items they came for.
    // The parameter is then taken out of the address bar (replaceState, so no new history entry), so a reload,
    // e.g. after ticking a task, keeps whatever the user changes next instead of going back to this view.
    const url = new URL(window.location.href);
    if (url.searchParams.has("view")) {
        const linkedView = viewButtons.find(button => button.dataset.viewKey === url.searchParams.get("view"));
        if (linkedView) {
            selectQuickView(linkedView);
            searchBox.value = "";
        }
        url.searchParams.delete("view");
        history.replaceState(history.state, "", url);
    }

    applyFilters();
}

// Projects page: the shared filters (setUpFilters) plus "Sort by". Every project is drawn twice, as a
// grid card and a list row, and both carry the data-project-* attributes, so one pass hides, shows or
// reorders both views and they always agree. "Sort by" orders on
//   data-project-name / -date (yyyy-MM-dd) / -progress (0-100)
function setUpProjectFilters() {
    const items = [...document.querySelectorAll("[data-project-item]")];
    const orderSelect = document.querySelector("[data-project-sort]");
    // The list view's Project / Progress / Due header buttons (Project/Index).
    const sortHeaders = [...document.querySelectorAll("[data-project-sort-header]")];

    const byName = (a, b) => compareText(a.dataset.projectName, b.dataset.projectName);

    // Each sorter is a compare function. A yyyy-MM-dd string sorts correctly as plain text.
    // dir is 1 for the natural direction below and -1 when the user flipped it.
    const sorters = {
        // Finished projects last (same rule as the server's default order, and kept when flipped),
        // then soonest due first.
        due: (a, b, dir) =>
            (a.dataset.projectDue === "finished") - (b.dataset.projectDue === "finished") ||
            dir * a.dataset.projectDate.localeCompare(b.dataset.projectDate) ||
            byName(a, b),
        name: (a, b, dir) => dir * byName(a, b),
        // Most complete first.
        progress: (a, b, dir) =>
            dir * (Number(b.dataset.projectProgress) - Number(a.dataset.projectProgress)) || byName(a, b)
    };
    // What each sorter's natural direction means, for the headers' arrows and screen reader text.
    const naturalDirection = { due: "ascending", name: "ascending", progress: "descending" };

    // The Sort select stays the one source of truth for *what* is sorted on. The direction lives here and
    // isn't saved: picking another sort (in the select or a header) starts again in its natural direction.
    let currentSort = null;
    let flipped = false;

    // Runs after every filter change (setUpFilters calls it with the select's value).
    function applySort(sortBy) {
        if (!sorters[sortBy]) sortBy = "due";
        if (sortBy !== currentSort) {
            currentSort = sortBy;
            flipped = false;
        }

        const dir = flipped ? -1 : 1;
        // sortInPlace sorts the grid cards and the list rows separately (they have different parents).
        sortInPlace(items, (a, b) => sorters[sortBy](a, b, dir));
        showSortOnHeaders(sortBy);
    }

    // Marks the sorted header (the CSS draws its arrow from data-sort-dir) and clears the others.
    function showSortOnHeaders(sortBy) {
        const natural = naturalDirection[sortBy];
        const direction = flipped ? (natural === "ascending" ? "descending" : "ascending") : natural;

        for (const header of sortHeaders) {
            const isSorted = header.dataset.projectSortHeader === sortBy;
            if (isSorted) header.dataset.sortDir = direction;
            else delete header.dataset.sortDir;
            header.querySelector("[data-sort-label]").textContent = isSorted ? `, sorted ${direction}` : "";
        }
    }

    // A header click picks that sort in the select, or flips the direction if it's already the sort.
    // Dispatching "change" runs the same path as using the select itself (setUpFilters listens for it),
    // so the filters, the saved settings and the result count all stay in step.
    for (const header of sortHeaders) {
        header.addEventListener("click", () => {
            const sortBy = header.dataset.projectSortHeader;
            if (sortBy === currentSort) flipped = !flipped;
            else orderSelect.value = sortBy;
            orderSelect.dispatchEvent(new Event("change"));
        });
    }

    setUpFilters({
        prefix: "project",
        noun: "project",
        items,
        // Every project is drawn twice (grid card + list row), so count from the grid only.
        countedItems: [...document.querySelectorAll("#project-grid > [data-project-item]")],
        orderSelect,
        applyOrder: applySort
    });
}

// Tasks page: the shared filters (setUpFilters) plus the Priority and Project checkbox groups and
// "Group by". Besides the shared attributes, every task row carries
//   data-task-priority="<TaskPriority>"  what the Priority checkboxes match
//   data-task-project-id="<id>"          what the Project checkboxes match
//   data-task-due-label / -due-color / -due-order, -project-name, -priority-rank, -date
//                                        what "Group by" sorts and labels on
// ("Include archived projects" is not handled here: it reloads the page, because the server leaves those tasks out.)
function setUpTaskFilters() {
    const rows = [...document.querySelectorAll("[data-task-item]")];
    const table = document.getElementById("task-table");
    const tableBody = table?.querySelector(".data-table");
    // Not on the Tasks page, or it has no tasks at all (the server shows its own empty state then).
    if (!tableBody) return;

    // For each "Group by" option: how to order rows, and which header a row goes under
    // (label: null means no headers). Array.sort is stable, and we always start from the
    // server's order (due date, then name), so rows within a group stay in that order.
    const groupings = {
        due: {
            compare: (a, b) => Number(a.dataset.taskDueOrder) - Number(b.dataset.taskDueOrder),
            label: row => row.dataset.taskDueLabel,
            color: row => row.dataset.taskDueColor
        },
        project: {
            compare: (a, b) => compareText(a.dataset.taskProjectName, b.dataset.taskProjectName),
            label: row => row.dataset.taskProjectName
        },
        priority: {
            // Critical first.
            compare: (a, b) => Number(b.dataset.taskPriorityRank) - Number(a.dataset.taskPriorityRank),
            label: row => row.dataset.taskPriority
        },
        none: {
            // A yyyy-MM-dd string sorts correctly as plain text.
            compare: (a, b) => a.dataset.taskDate.localeCompare(b.dataset.taskDate),
            label: null
        }
    };

    function makeGroupHeader(label, color) {
        // textContent (not innerHTML), so a project name can never be read as HTML.
        const header = document.createElement("div");
        header.className = "group-header";
        const title = document.createElement("span");
        title.textContent = label;
        if (color) title.style.color = color;
        const count = document.createElement("span");
        count.className = "badge badge-muted";
        header.append(title, count);
        return { header, count };
    }

    // Re-sorts the rows and rebuilds the group headers, with counts of the rows still shown.
    function renderGroups(groupBy) {
        tableBody.querySelectorAll(".group-header").forEach(header => header.remove());

        const grouping = groupings[groupBy] ?? groupings.due;
        const sorted = [...rows].sort(grouping.compare);

        let currentLabel = null;
        let currentCount = null;
        let shownInGroup = 0;

        for (const row of sorted) {
            // append() moves the existing row, so the table's header row stays first.
            tableBody.append(row);
            if (!grouping.label || row.hidden) continue;

            const label = grouping.label(row);
            if (label !== currentLabel) {
                const { header, count } = makeGroupHeader(label, grouping.color?.(row));
                row.before(header);
                currentLabel = label;
                currentCount = count;
                shownInGroup = 0;
            }
            currentCount.textContent = String(++shownInGroup);
        }
    }

    setUpFilters({
        prefix: "task",
        noun: "task",
        items: rows,
        optionalGroups: [
            {
                name: "Priority",
                boxes: [...document.querySelectorAll("[data-task-priority-option]")],
                itemKey: "taskPriority",
                savedKey: "priorities"
            },
            {
                name: "Project",
                boxes: [...document.querySelectorAll("[data-task-project-option]")],
                itemKey: "taskProjectId",
                savedKey: "projectIds"
            }
        ],
        orderSelect: document.querySelector("[data-task-group-by]"),
        applyOrder: renderGroups,
        resultsElement: table,
        // The archived chip is drawn by the server, but it is still a filter that is on.
        serverFilters: document.querySelector("[data-archived-chip]") ? 1 : 0
    });
}

// Trash page: the type tabs (All / Projects / Tasks), the search box and "Sort".
// Each row carries data-trash-item="project|task", data-trash-text (what the search looks at),
// data-trash-name and data-trash-date (ISO date).
function setUpTrashFilters() {
    const filters = document.querySelectorAll("[data-trash-filter]");
    const search = document.querySelector("[data-trash-search]");
    const sortSelect = document.querySelector("[data-trash-sort]");
    const items = [...document.querySelectorAll("[data-trash-item]")];
    const summary = document.querySelector("[data-trash-summary]");
    const table = document.getElementById("trash-table");
    const noResults = document.getElementById("trash-no-results");
    const clearButtons = document.querySelectorAll("[data-trash-clear-filters]");
    const clearAllButton = document.querySelector("[data-trash-clear-all]");
    // Not on the Trash page, or the trash is empty (the server shows its own empty state then).
    if (!search || !sortSelect || !summary || !table || !noResults) return;

    // Restore and Delete forever reload the page, so the tab, search and sort are saved for this tab
    // (sessionStorage, like Projects and Tasks: see loadSavedFilters) and put back on load.
    const FILTERS_KEY = "trashFilters";
    const saveState = () =>
        saveFilters(FILTERS_KEY, { type: activeFilter, search: search.value, sort: sortSelect.value });

    let activeFilter = "all";

    const matchesType = (item, type) => type === "all" || item.dataset.trashItem === type;
    const matchesSearch = (item, searchText) => item.dataset.trashText.toLowerCase().includes(searchText);

    function filterItems() {
        const searchText = search.value.trim().toLowerCase();

        items.forEach(item => {
            item.hidden = !(matchesType(item, activeFilter) && matchesSearch(item, searchText));
        });

        // Each tab counts the rows it would show with the current search.
        filters.forEach(button => {
            const count = items.filter(item =>
                matchesType(item, button.dataset.trashFilter) && matchesSearch(item, searchText)).length;
            button.querySelector(".view-tab-count").textContent = String(count);
        });

        // Clear all only makes sense while something is narrowing the list.
        if (clearAllButton) clearAllButton.hidden = activeFilter === "all" && searchText === "";

        showResultCount({
            items, noun: "item", summary, noResults, resultsElement: table,
            searchText: search.value.trim(),
            filterCount: activeFilter === "all" ? 0 : 1 // the Projects / Tasks tab
        });

        saveState();
    }

    // aria-pressed marks the chosen tab; the CSS (.view-tab[aria-pressed="true"]) draws its underline.
    function setFilter(type) {
        activeFilter = type;
        filters.forEach(button => {
            button.setAttribute("aria-pressed", String(button.dataset.trashFilter === type));
        });
        filterItems();
    }

    const byName = (a, b) => compareText(a.dataset.trashName, b.dataset.trashName);
    // data-trash-date is an ISO date string, so plain text order is date order.
    const sorters = {
        newest: (a, b) => b.dataset.trashDate.localeCompare(a.dataset.trashDate) || byName(a, b),
        oldest: (a, b) => a.dataset.trashDate.localeCompare(b.dataset.trashDate) || byName(a, b),
        name: byName
    };

    function sortItems() {
        sortInPlace(items, sorters[sortSelect.value] ?? sorters.newest);
        saveState();
    }

    filters.forEach(button => {
        button.addEventListener("click", () => setFilter(button.dataset.trashFilter));
    });

    // Back to the starting view: all items, no search.
    clearButtons.forEach(button => {
        button.addEventListener("click", () => {
            search.value = "";
            setFilter("all");
            search.focus();
        });
    });

    search.addEventListener("input", filterItems);
    sortSelect.addEventListener("change", sortItems);

    // Put back what was chosen before the reload. Only known tab values are trusted; restoreControl skips
    // a sort the select no longer offers. Sorting now (not only on "change") also covers a select the
    // browser itself restored after Back, which used to read "Name" over rows still in newest-first order.
    const saved = loadSavedFilters(FILTERS_KEY);
    restoreControl(search, saved.search);
    restoreControl(sortSelect, saved.sort);
    sortItems();
    setFilter([...filters].some(button => button.dataset.trashFilter === saved.type) ? saved.type : "all");
}

setUpThemeToggle();
setUpNavMenu();
setUpProjectViewToggle();
setUpModalForms();
setUpModalFieldHelpers(); // after setUpModalForms, so the due hints see the browser's today
setUpUnsavedNotes();
setUpToastStack();
showServerToasts();
setUpClickOutsideToClose();
setUpRowMenus();
setUpRequiredFieldChecks();
setUpPasswordFields();
setUpModalButtons();
setUpSubmitOnChange();
setUpHistoryBack();
setUpCopyButtons();
setUpAddTaskButtons();
setUpProjectFilters();
setUpTaskFilters();
setUpTrashFilters();
setUpEmptyTrashDialog();
// The IdPrefix of each _ConfirmDialog: the two in _Layout, then the two on the Trash page.
["confirm-trash", "confirm-task-trash", "confirm-purge-project", "confirm-purge-task"]
    .forEach(name => setUpConfirmDialog(name));
