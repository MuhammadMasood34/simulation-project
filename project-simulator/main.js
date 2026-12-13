const standardFields = {
    uniform: ["uniformMin", "uniformMax"],
    gamma: ["gammaMean", "gammaShape"],
    normal: ["normalMean", "normalSD"],
};
const gg1ArrivalFields = {
    uniform: ["interarrivalMin", "interarrivalMax"],
    gamma: ["interarrivalmean", "interarrivalShape"],
    normal: ["interarrivalMean", "interarrivalSD"],
};
const gg1ServiceFields = {
    uniform: ["serviceMin", "serviceMax"],
    gamma: ["servicemean", "serviceShape"],
    normal: ["serviceMean", "serviceSD"],
};
const ggCServiceFields = {
    uniform: ["serviceUniformMin", "serviceUniformMax"],
    gamma: ["serviceGammaMean", "serviceGammaShape"],
    normal: ["serviceNormalMean", "serviceNormalSD"],
};

function fieldValue(id) {
    return document.getElementById(id).value;
}

function showDistributionFields(selectorId, prefix = "", suffix = "Inputs") {
    const selected = fieldValue(selectorId);
    for (const type of Object.keys(standardFields)) {
        const name = prefix ? prefix + type[0].toUpperCase() + type.slice(1) : type;
        document.getElementById(name + suffix).classList.toggle("hidden", selected !== type);
    }
}

function updateInputs() {
    showDistributionFields("distributionType");
}

function updateGG1Inputs() {
    showDistributionFields("interarrivalType");
    showDistributionFields("serviceType", "service");
}

function updateGGCInputs() {
    showDistributionFields("interarrivalType", "", "GgcInputs");
    showDistributionFields("serviceType", "service", "GgcInputs");
}

function readGeneral(selectorId, fields, label) {
    const type = fieldValue(selectorId);
    const values = (fields[type] ?? []).map(fieldValue);
    return QueueCore.makeDistribution(type, values, label);
}

function meanFromRate(id, label) {
    const rate = QueueCore.positiveInput(fieldValue(id), label);
    return QueueCore.makeDistribution("exponential", [1 / rate], label === "Arrival rate" ? "Time between arrivals" : "Service time");
}

function getServerCount() {
    return QueueCore.wholeNumber(fieldValue("Servers"), "Number of servers", 1, 1000);
}

function showCalculation(readInputs) {
    const fields = document.querySelectorAll("#show p[id]");
    for (const field of fields) field.textContent = "";

    try {
        const { arrival, service, servers } = readInputs();
        const result = QueueCore.steadyState(arrival, service, servers);
        const metrics = {
            interarrival: arrival.mean,
            service: service.mean,
            rho: result.utilization,
            VARIANCE: service.variance,
            VARIANCEA: arrival.variance,
            VARIANCES: service.variance,
            lq: result.queueLength,
            wq: result.wait,
            w: result.turnaround,
            L: result.systemLength,
        };
        for (const field of fields) {
            const value = metrics[field.id];
            field.textContent = value > 0 && (value < 0.00005 || value >= 1e8)
                ? value.toExponential(4)
                : value.toFixed(4);
        }
    } catch (error) {
        if (!(error instanceof RangeError)) throw error;
        alert(error.message);
    }
}

function calculateMarkovian(multiServer) {
    showCalculation(() => ({
        arrival: meanFromRate("Mean1", "Arrival rate"),
        service: meanFromRate("Mean2", "Service rate"),
        servers: multiServer ? getServerCount() : 1,
    }));
}

function calculateGeneralService(multiServer) {
    showCalculation(() => ({
        arrival: QueueCore.makeDistribution("exponential", [fieldValue("Mean-arr")], "Time between arrivals"),
        service: readGeneral("distributionType", standardFields, "Service time"),
        servers: multiServer ? getServerCount() : 1,
    }));
}

function calculateGeneralQueue(multiServer) {
    showCalculation(() => ({
        arrival: readGeneral("interarrivalType", multiServer ? standardFields : gg1ArrivalFields, "Time between arrivals"),
        service: readGeneral("serviceType", multiServer ? ggCServiceFields : gg1ServiceFields, "Service time"),
        servers: multiServer ? getServerCount() : 1,
    }));
}

function data() { calculateMarkovian(false); }
function mmc() { calculateMarkovian(true); }
function mg1() { calculateGeneralService(false); }
function mgc() { calculateGeneralService(true); }
function gg1() { calculateGeneralQueue(false); }
function ggc() { calculateGeneralQueue(true); }
