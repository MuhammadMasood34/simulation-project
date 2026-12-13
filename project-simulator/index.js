const simulationForm = document.getElementById("simulation-form");
const modelInput = document.getElementById("queuing-model");
const messages = document.getElementById("simulation-message");
const results = document.getElementById("simulation-results");
const distributionFields = {
    exponential: [["Mean time", "2"]],
    uniform: [["Minimum", "1"], ["Maximum", "3"]],
    gamma: [["Shape (α)", "2"], ["Scale (β)", "1"]],
    normal: [["Mean", "2"], ["Standard deviation", "0.5"]],
};

function updateDistribution(containerId, general, label) {
    const container = document.getElementById(containerId);
    const selector = container.querySelector("select");
    const inputs = container.querySelectorAll("input");
    selector.closest("label").hidden = !general;

    const type = general ? selector.value : "exponential";
    const fields = distributionFields[type];
    inputs.forEach((input, index) => {
        const field = fields[index];
        const wrapper = input.closest("label");
        wrapper.hidden = !field;
        if (field) {
            wrapper.querySelector("span").textContent = type === "exponential" ? "Mean " + label : field[0];
            input.placeholder = field[1];
        }
        if (input.dataset.distribution !== type) {
            input.value = "";
            input.dataset.distribution = type;
        }
    });
}

function updateQueuingInputs() {
    const [arrivalModel, serviceModel, servers] = modelInput.value.split("/");
    document.getElementById("numServers").closest("label").hidden = servers !== "C";
    updateDistribution("arrival-settings", arrivalModel === "G", "time between arrivals");
    updateDistribution("service-settings", serviceModel === "G", "service time");
    results.hidden = true;
    messages.textContent = "";
}

function readDistribution(containerId, model, label) {
    const container = document.getElementById(containerId);
    const type = model === "G" ? container.querySelector("select").value : "exponential";
    const values = Array.from(container.querySelectorAll("input"), input => input.value);
    return QueueCore.makeDistribution(type, values, label);
}

const timeFormat = new Intl.NumberFormat("en-US", { maximumFractionDigits: 4 });
const percentFormat = new Intl.NumberFormat("en-US", { style: "percent", maximumFractionDigits: 2 });

function formatTime(value) {
    return value !== 0 && (Math.abs(value) < 0.0001 || Math.abs(value) >= 1e8)
        ? value.toExponential(3)
        : timeFormat.format(value);
}

function customerColor(id, count) {
    return "hsl(" + ((id - 1) * 360 / count) + " 65% 42%)";
}

function renderSchedule(run) {
    const table = document.getElementById("simulation_table").tBodies[0];
    const rows = document.createDocumentFragment();

    for (const customer of run.customers) {
        const row = document.createElement("tr");
        const { id, interarrival, arrival, service, start, end, turnaround, wait, server } = customer;
        const values = [id, ...[interarrival, arrival, service, start, end, turnaround, wait, wait].map(formatTime), server];
        for (const value of values) row.insertCell().textContent = value;
        rows.appendChild(row);
    }
    table.replaceChildren(rows);

    const charts = document.getElementById("gantt-charts");
    charts.replaceChildren();
    const utilization = document.getElementById("server-utilization");
    utilization.replaceChildren();

    run.servers.forEach((server, index) => {
        const label = "Server " + (index + 1);
        const title = document.createElement("h3");
        title.textContent = label;
        const timeline = document.createElement("div");
        timeline.className = "server-timeline";
        timeline.setAttribute("aria-label", label + " service timeline");

        if (run.duration > 0) {
            for (const { start, end, id } of server.intervals) {
                const bar = document.createElement("span");
                bar.style.flexBasis = ((end - start) / run.duration) * 100 + "%";
                bar.style.backgroundColor = id ? customerColor(id, run.customers.length) : "#ddd";
                bar.title = (id ? "Customer " + id : "Idle") + " · " + formatTime(start) + "–" + formatTime(end);
                timeline.appendChild(bar);
            }
        }
        charts.append(title, timeline);

        const item = document.createElement("li");
        item.textContent = label + " utilization " + percentFormat.format(server.utilization);
        utilization.appendChild(item);
    });

    const average = key => run.customers.reduce((mean, customer, index) =>
        mean + (customer[key] - mean) / (index + 1), 0);
    document.getElementById("avg-turnaround").textContent = formatTime(average("turnaround"));
    document.getElementById("avg-wait").textContent = formatTime(average("wait"));
    document.getElementById("avg-response").textContent = formatTime(average("wait"));
}

function renderArrivalChart(customers) {
    const canvas = document.getElementById("arrivalChart");
    const chart = canvas.getContext("2d");
    const left = 124;
    const right = canvas.width - 20;
    const top = 15;
    const bottom = canvas.height - 45;
    const max = customers.at(-1).arrival;
    const x = index => left + (right - left) * index / Math.max(1, customers.length - 1);
    const y = value => bottom - (max ? value / max : 0) * (bottom - top);

    chart.clearRect(0, 0, canvas.width, canvas.height);
    chart.font = "14px sans-serif";
    chart.fillStyle = "#333";
    chart.strokeStyle = "#ddd";

    for (let tick = 0; tick <= (max ? 4 : 0); tick++) {
        const ratio = tick / 4;
        const position = bottom - ratio * (bottom - top);
        chart.beginPath();
        chart.moveTo(left, position);
        chart.lineTo(right, position);
        chart.stroke();
        chart.fillText(formatTime(max * ratio), 8, position + 5);
    }
    chart.fillText("Customer 1", left, bottom + 25);
    if (customers.length > 1) {
        chart.textAlign = "right";
        chart.fillText("Customer " + customers.length, right, bottom + 25);
        chart.textAlign = "left";
    }
    chart.strokeStyle = "#315ca6";
    chart.lineWidth = 2;
    chart.beginPath();
    chart.moveTo(x(0), y(customers[0].arrival));
    if (customers.length === 1) chart.lineTo(x(0) + 3, y(customers[0].arrival));
    customers.forEach((customer, index) => chart.lineTo(x(index), y(customer.arrival)));
    chart.stroke();
}

function renderMetricBars(id, customers, key) {
    const container = document.getElementById(id);
    const max = Math.max(...customers.map(customer => customer[key]));
    const bars = customers.map(customer => {
        const bar = document.createElement("div");
        bar.style.height = (max ? Math.max(1, (customer[key] / max) * 100) : 1) + "%";
        bar.style.backgroundColor = customerColor(customer.id, customers.length);
        bar.title = "Customer " + customer.id + " · " + formatTime(customer[key]);
        return bar;
    });
    container.replaceChildren(...bars);
}

function Calculate(event) {
    event.preventDefault();
    results.hidden = true;
    messages.textContent = "";

    try {
        if (!modelInput.value) throw new RangeError("Select a queueing model.");
        const [arrivalModel, serviceModel, serverModel] = modelInput.value.split("/");
        const serverCount = serverModel === "C"
            ? QueueCore.wholeNumber(simulationForm.elements.numServers.value, "Number of servers", 2, 5)
            : 1;
        const count = QueueCore.wholeNumber(simulationForm.elements.numCustomers.value, "Number of customers", 1, 1000);
        const arrival = readDistribution("arrival-settings", arrivalModel, "Time between arrivals");
        const service = readDistribution("service-settings", serviceModel, "Service time");
        const gaps = Array.from({ length: count }, (_, index) => index === 0 ? 0 : arrival.sample(Math.random));
        const durations = Array.from({ length: count }, () => service.sample(Math.random));
        const run = QueueCore.simulateQueue(gaps, durations, serverCount);

        renderSchedule(run);
        renderArrivalChart(run.customers);
        renderMetricBars("waitTimeBarGraph", run.customers, "wait");
        renderMetricBars("responseTimeBarGraph", run.customers, "wait");
        renderMetricBars("turnaroundTimeBarGraph", run.customers, "turnaround");
        if (service.mean / arrival.mean / serverCount >= 1) {
            messages.textContent = "Offered load is at least 100%. This finite run has results, but the queue has no steady state.";
        }
        results.hidden = false;
    } catch (error) {
        if (!(error instanceof RangeError)) throw error;
        messages.textContent = error.message;
    }
}

simulationForm.addEventListener("submit", Calculate);
simulationForm.addEventListener("input", () => {
    results.hidden = true;
    messages.textContent = "";
});
modelInput.addEventListener("change", updateQueuingInputs);
for (const id of ["arrival-settings", "service-settings"]) {
    document.querySelector("#" + id + " select").addEventListener("change", updateQueuingInputs);
}
updateQueuingInputs();
