const el = id => document.getElementById(id);
let currentUser = null;
let selectedPerformance = null;
let selectedScreening = null;
let selectedSeat = null;
let editingPerformance = null;

async function request(url, options = {}) {
    const response = await fetch(url, { ...options, headers: { ...(options.headers || {}) } });
    if (response.status === 401) throw new Error("Войдите в систему, чтобы продолжить.");
    if (response.status === 403) throw new Error("У вас недостаточно прав для этого действия.");
    if ([400, 404, 409].includes(response.status)) {
        const message = await response.json();
        throw new Error(typeof message === "string" ? message : "Проверьте введённые данные.");
    }
    if (!response.ok) throw new Error("Ошибка сервера. Проверьте подключение к базе данных.");
    if (response.status === 204) return null;
    const type = response.headers.get("content-type") || "";
    return type.includes("application/json") ? response.json() : response.text();
}

function showPage(id) {
    ["loginPage", "mainPage", "bookingPage", "cartPage", "orderPage", "hallPage", "editPage"].forEach(page => {
        el(page).hidden = page !== id;
    });
}

el("loginForm").onsubmit = async event => {
    event.preventDefault();
    el("loginError").textContent = "";
    try {
        currentUser = await request("/login", {
            method: "POST", headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ login: el("login").value.trim(), password: el("password").value })
        });
        el("toolbar").hidden = false;
        el("account").textContent = currentUser.login;
        el("showOrders").hidden = !["manager", "admin"].includes(currentUser.role);
        el("newPerformance").hidden = currentUser.role !== "admin";
        el("manageHalls").hidden = currentUser.role !== "admin";
        showPage("mainPage");
        await loadGenres();
        if (currentUser.role === "admin") await loadHalls();
        await loadPerformances();
    } catch (error) { el("loginError").textContent = error.message; }
};

async function loadGenres() {
    const genres = await request("/genres");
    el("genre").replaceChildren(new Option("Все жанры", ""));
    el("editGenre").replaceChildren(new Option("Выберите жанр", ""));
    genres.forEach(genre => {
        el("genre").add(new Option(genre, genre));
        el("editGenre").add(new Option(genre, genre));
    });
}

async function loadHalls(selectedId = "") {
    const halls = await request("/halls");
    el("editHall").replaceChildren(new Option("Не выбирать зал", ""));
    halls.forEach(hall => el("editHall").add(new Option(`${hall.name} · ${hall.capacity} мест`, hall.id)));
    if (selectedId) el("editHall").value = String(selectedId);
}

async function loadPerformances() {
    const params = new URLSearchParams({ search: el("search").value, genre: el("genre").value, sort: el("sort").value });
    const items = await request("/performances?" + params);
    const list = el("performances");
    list.replaceChildren();
    el("notice").textContent = items.length ? "" : "По вашему запросу спектаклей не найдено.";
    items.forEach(item => {
        const card = document.createElement("article");
        card.className = "performance-card";
        const genre = document.createElement("span"); genre.className = "genre"; genre.textContent = item.genre;
        const title = document.createElement("h3"); title.textContent = item.title;
        const duration = document.createElement("p"); duration.textContent = "Продолжительность: " + item.duration + " мин.";
        const date = document.createElement("p"); date.textContent = "Ближайший сеанс: " + item.nextShow;
        const choose = document.createElement("button"); choose.className = "primary"; choose.textContent = "Выбрать места";
        choose.onclick = () => openBooking(item);
        card.append(genre, title, duration, date, choose);
        if (currentUser.role === "admin") {
            const edit = document.createElement("button"); edit.className = "back"; edit.textContent = "Изменить спектакль";
            edit.onclick = () => openEdit(item);
            card.append(edit);
        }
        list.append(card);
    });
}

el("searchButton").onclick = () => loadPerformances().catch(showNotice);
el("genre").onchange = () => loadPerformances().catch(showNotice);
el("sort").onchange = () => loadPerformances().catch(showNotice);
el("search").onkeydown = event => { if (event.key === "Enter") loadPerformances().catch(showNotice); };
function showNotice(error) { el("notice").textContent = error.message; }

async function openBooking(performance) {
    selectedPerformance = performance;
    selectedSeat = null;
    el("bookingTitle").textContent = performance.title;
    el("bookingError").textContent = "";
    showPage("bookingPage");
    const screenings = await request(`/performances/${performance.id}/screenings`);
    el("screening").replaceChildren();
    const adminActions = el("screeningAdminActions");
    adminActions.replaceChildren();
    adminActions.hidden = currentUser.role !== "admin" || screenings.length === 0;
    screenings.forEach(s => {
        el("screening").add(new Option(`${s.start.replace("T", " ")} · ${s.hall}`, s.id));
        if (currentUser.role === "admin") {
            const row = document.createElement("div"); row.className = "admin-row";
            const label = document.createElement("span"); label.textContent = `${s.start.replace("T", " ")} · ${s.hall}`;
            const remove = document.createElement("button"); remove.className = "danger-button"; remove.textContent = "Удалить сеанс";
            remove.onclick = async () => {
                if (!confirm(`Удалить сеанс ${s.start.replace("T", " ")} в зале «${s.hall}»?`)) return;
                try { await request(`/screenings/${s.id}`, { method: "DELETE" }); await openBooking(performance); }
                catch (error) { el("bookingError").textContent = error.message; }
            };
            row.append(label, remove); adminActions.append(row);
        }
    });
    if (!screenings.length) {
        el("bookingError").textContent = "Для этого спектакля пока нет будущих сеансов.";
        el("seats").replaceChildren();
        el("addToCart").disabled = true;
        return;
    }
    await loadSeats();
}

async function loadSeats() {
    selectedScreening = Number(el("screening").value);
    selectedSeat = null;
    el("addToCart").disabled = true;
    const seats = await request(`/screenings/${selectedScreening}/seats`);
    const container = el("seats"); container.replaceChildren();
    seats.forEach(seat => {
        const button = document.createElement("button");
        button.className = "seat" + (seat.taken ? " taken" : "");
        button.textContent = seat.seat;
        button.title = `Ряд ${seat.row}, место ${seat.seat} · ${seat.category} · ${seat.price} ₽`;
        button.disabled = seat.taken;
        if (!seat.taken) button.onclick = () => {
            container.querySelectorAll(".seat.selected").forEach(x => x.classList.remove("selected"));
            button.classList.add("selected");
            selectedSeat = seat;
            el("seatInfo").textContent = `Ряд ${seat.row}, место ${seat.seat} · ${seat.category} · ${seat.price} ₽`;
            el("addToCart").disabled = false;
        };
        container.append(button);
    });
}
el("screening").onchange = () => loadSeats().catch(error => el("bookingError").textContent = error.message);
el("addToCart").onclick = async () => {
    if (!selectedSeat) return;
    try {
        const message = await request("/cart", { method: "POST", headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ screeningId: selectedScreening, seatId: selectedSeat.id }) });
        el("bookingError").textContent = message;
        el("addToCart").disabled = true;
        await loadSeats();
    } catch (error) { el("bookingError").textContent = error.message; }
};
el("bookingBack").onclick = () => showPage("mainPage");

async function loadCart() {
    showPage("cartPage");
    el("cartStatus").textContent = "Загрузка…";
    el("cartList").replaceChildren();
    el("cartTotal").textContent = "";
    el("checkout").hidden = true;
    try {
        const items = await request("/cart");
        el("cartStatus").textContent = items.length ? "" : "Корзина пуста.";
        let total = 0;
        items.forEach(item => {
            total += item.price;
            const row = document.createElement("article");
            const info = document.createElement("span");
            info.textContent = `${item.title} · ${item.start} · ${item.hall} · ряд ${item.row}, место ${item.seat}`;
            const price = document.createElement("strong"); price.textContent = item.price.toLocaleString("ru-RU") + " ₽";
            const remove = document.createElement("button"); remove.textContent = "Убрать";
            remove.onclick = async () => { await request(`/cart/${item.id}`, { method: "DELETE" }); await loadCart(); };
            row.append(info, price, remove); el("cartList").append(row);
        });
        if (items.length) {
            el("cartTotal").textContent = "Итого: " + total.toLocaleString("ru-RU") + " ₽";
            el("checkout").hidden = false;
        }
    } catch (error) { el("cartStatus").textContent = error.message; }
}
el("showCart").onclick = () => loadCart();
el("cartBack").onclick = () => showPage("mainPage");
el("checkout").onclick = async () => {
    if (!confirm("Оформить заказ и забронировать выбранные места?")) return;
    el("checkout").disabled = true;
    try {
        const result = await request("/checkout", { method: "POST" });
        el("cartStatus").textContent = `Заказ №${result.orderId} оформлен. Сумма: ${result.total.toLocaleString("ru-RU")} ₽.`;
        el("cartList").replaceChildren(); el("cartTotal").textContent = ""; el("checkout").hidden = true;
    } catch (error) { el("cartStatus").textContent = error.message; }
    finally { el("checkout").disabled = false; }
};

async function loadOrders() {
    showPage("orderPage");
    el("ordersStatus").textContent = "Загрузка…";
    el("ordersList").replaceChildren();
    try {
        const orders = await request("/orders");
        el("ordersStatus").textContent = orders.length ? "" : "Заказов пока нет.";
        const grouped = new Map();
        orders.forEach(item => { if (!grouped.has(item.id)) grouped.set(item.id, []); grouped.get(item.id).push(item); });
        grouped.forEach(items => {
            const order = items[0]; const card = document.createElement("article"); card.className = "order-card";
            const heading = document.createElement("h3"); heading.textContent = `Заказ №${order.id} · ${order.customer}`; card.append(heading);
            let sum = 0;
            items.forEach(item => {
                sum += item.price;
                const p = document.createElement("p"); p.textContent = `${item.title} · ${item.start} · ${item.hall}, ряд ${item.row}, место ${item.seat} · ${item.price.toLocaleString("ru-RU")} ₽`;
                card.append(p);
            });
            const total = document.createElement("strong"); total.textContent = "Итого: " + sum.toLocaleString("ru-RU") + " ₽"; card.append(total);
            const status = document.createElement("select");
            ["Новый", "В работе", "Выполнен", "Отменён"].forEach(x => status.add(new Option(x, x)));
            status.value = order.status;
            if (["manager", "admin"].includes(currentUser.role)) {
                const save = document.createElement("button"); save.className = "primary"; save.textContent = "Сохранить статус";
                save.onclick = async () => {
                    try { await request(`/orders/${order.id}`, { method: "PUT", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ status: status.value }) }); await loadOrders(); }
                    catch (error) { el("ordersStatus").textContent = error.message; }
                };
                card.append(status, save);
            } else {
                const label = document.createElement("p"); label.textContent = "Статус: " + order.status; card.append(label);
            }
            el("ordersList").append(card);
        });
    } catch (error) { el("ordersStatus").textContent = error.message; }
}
el("showOrders").onclick = loadOrders;
el("closeOrders").onclick = () => showPage("mainPage");

async function loadHallManagement() {
    showPage("hallPage");
    el("hallStatus").textContent = "Загрузка…";
    el("hallList").replaceChildren();
    try {
        const halls = await request("/halls");
        el("hallStatus").textContent = halls.length ? "" : "Залов пока нет.";
        halls.forEach(hall => {
            const row = document.createElement("article"); row.className = "admin-row hall-row";
            const info = document.createElement("div");
            const title = document.createElement("strong"); title.textContent = hall.name;
            const capacity = document.createElement("p"); capacity.textContent = `${hall.capacity} мест`;
            info.append(title, capacity);
            const actions = document.createElement("div"); actions.className = "admin-actions";
            const edit = document.createElement("button"); edit.className = "light-button"; edit.textContent = "Изменить";
            edit.onclick = async () => {
                const name = prompt("Название зала:", hall.name);
                if (name === null) return;
                const rawCapacity = prompt("Количество мест:", String(hall.capacity));
                if (rawCapacity === null) return;
                const newCapacity = Number(rawCapacity);
                try {
                    await request(`/halls/${hall.id}`, { method: "PUT", headers: { "Content-Type": "application/json" },
                        body: JSON.stringify({ name: name.trim(), capacity: newCapacity }) });
                    await loadHallManagement();
                } catch (error) { el("hallStatus").textContent = error.message; }
            };
            const remove = document.createElement("button"); remove.className = "danger-button"; remove.textContent = "Удалить";
            remove.onclick = async () => {
                if (!confirm(`Удалить зал «${hall.name}»?`)) return;
                try { await request(`/halls/${hall.id}`, { method: "DELETE" }); await loadHallManagement(); }
                catch (error) { el("hallStatus").textContent = error.message; }
            };
            actions.append(edit, remove); row.append(info, actions); el("hallList").append(row);
        });
    } catch (error) { el("hallStatus").textContent = error.message; }
}
el("manageHalls").onclick = loadHallManagement;
el("hallBack").onclick = () => { showPage("mainPage"); loadPerformances().catch(showNotice); };

function openEdit(item = null) {
    editingPerformance = item;
    el("editHeading").textContent = item ? "Изменение спектакля" : "Добавление спектакля";
    el("editTitle").value = item?.title || "";
    el("editGenre").value = item?.genre || "";
    el("editDuration").value = item?.duration || "";
    el("editError").textContent = "";
    el("newGenreBox").hidden = true;
    el("newHallBox").hidden = true;
    el("firstScreeningBox").hidden = !!item;
    el("editScreeningTime").value = "";
    if (!item) loadHalls().catch(error => el("editError").textContent = error.message);
    showPage("editPage");
}
el("newPerformance").onclick = () => openEdit();
el("editBack").onclick = () => showPage("mainPage");
el("showNewGenre").onclick = () => { el("newGenreBox").hidden = !el("newGenreBox").hidden; el("newGenreName").focus(); };
el("addGenre").onclick = async () => {
    const name = el("newGenreName").value.trim();
    el("editError").textContent = "";
    if (name.length < 2) { el("editError").textContent = "Введите название жанра (минимум 2 символа)."; return; }
    try {
        const saved = await request("/genres", { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ name }) });
        await loadGenres();
        el("editGenre").value = saved;
        el("newGenreName").value = "";
        el("newGenreBox").hidden = true;
    } catch (error) { el("editError").textContent = error.message; }
};
el("showNewHall").onclick = () => { el("newHallBox").hidden = !el("newHallBox").hidden; el("newHallName").focus(); };
el("addHall").onclick = async () => {
    const name = el("newHallName").value.trim();
    const capacity = Number(el("newHallCapacity").value);
    el("editError").textContent = "";
    if (name.length < 2 || !Number.isInteger(capacity) || capacity < 1 || capacity > 1000) {
        el("editError").textContent = "Укажите название зала и количество мест от 1 до 1000.";
        return;
    }
    try {
        const hall = await request("/halls", { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ name, capacity }) });
        await loadHalls(hall.id);
        el("newHallName").value = "";
        el("newHallCapacity").value = "";
        el("newHallBox").hidden = true;
    } catch (error) { el("editError").textContent = error.message; }
};
el("performanceForm").onsubmit = async event => {
    event.preventDefault();
    const data = { title: el("editTitle").value.trim(), genre: el("editGenre").value.trim(), duration: Number(el("editDuration").value) };
    try {
        if (!editingPerformance && Boolean(el("editHall").value) !== Boolean(el("editScreeningTime").value)) {
            throw new Error("Чтобы создать первый сеанс, выберите и зал, и дату со временем.");
        }
        const result = await request(editingPerformance ? `/performances/${editingPerformance.id}` : "/performances", {
            method: editingPerformance ? "PUT" : "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(data)
        });
        if (!editingPerformance && el("editHall").value && el("editScreeningTime").value) {
            const added = await request("/screenings", { method: "POST", headers: { "Content-Type": "application/json" },
                body: JSON.stringify({ performanceId: result.id, hallId: Number(el("editHall").value), startTime: new Date(el("editScreeningTime").value).toISOString() }) });
        }
        showPage("mainPage"); await loadGenres(); await loadPerformances(); el("notice").textContent = "Изменения сохранены.";
    } catch (error) { el("editError").textContent = error.message; }
};

el("logout").onclick = async () => {
    await request("/logout", { method: "POST" });
    currentUser = null; el("toolbar").hidden = true; el("loginForm").reset(); showPage("loginPage");
};
