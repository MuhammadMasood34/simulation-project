const QueueCore = (() => {
    function numericInput(raw, label) {
        const text = String(raw).trim();
        const value = Number(text);
        if (!/^[+-]?(?:\d+(?:\.\d*)?|\.\d+)(?:e[+-]?\d+)?$/i.test(text) || !Number.isFinite(value)) {
            throw new RangeError(`${label} must be a finite number.`);
        }
        return value;
    }

    function positiveInput(raw, label) {
        const value = numericInput(raw, label);
        if (value <= 0) throw new RangeError(`${label} must be greater than zero.`);
        return value;
    }

    function wholeNumber(raw, label, min, max) {
        const value = numericInput(raw, label);
        if (!Number.isInteger(value) || value < min || value > max) {
            throw new RangeError(`${label} must be a whole number from ${min} to ${max}.`);
        }
        return value;
    }

    function standardNormal(random) {
        const radius = Math.sqrt(-2 * Math.log1p(-random()));
        return radius * Math.cos(2 * Math.PI * random());
    }

    // Evaluate the lower-truncated normal moments using Φ(mean / sd).
    function positiveNormalMoments(mean, sd) {
        if (sd === 0) return [mean, 0];
        const z = mean / sd;
        if (z > 9) return [mean, sd ** 2];

        const density = Math.exp(-(z ** 2) / 2) / Math.sqrt(2 * Math.PI);
        const t = 1 / (1 + 0.2316419 * z);
        const tail = density * t * (0.319381530 + t * (-0.356563782 +
            t * (1.781477937 + t * (-1.821255978 + t * 1.330274429))));
        const adjustment = density / (1 - tail);
        return [mean + sd * adjustment, (sd * Math.sqrt(1 - z * adjustment - adjustment ** 2)) ** 2];
    }

    function positiveNormalSample(mean, sd, random) {
        if (sd === 0) return mean;
        for (let attempt = 0; attempt < 128; attempt++) {
            const value = mean + sd * standardNormal(random);
            if (value > 0) return value;
        }
        throw new RangeError("Could not sample a positive Normal duration. Try again or adjust its parameters.");
    }

    // Marsaglia–Tsang for shape >= 1, with a shape boost below 1.
    function gammaSample(shape, scale, random) {
        if (shape < 1) {
            return gammaSample(shape + 1, scale, random) * Math.exp(Math.log1p(-random()) / shape);
        }

        const d = shape - 1 / 3;
        const c = 1 / (3 * Math.sqrt(d));
        for (let attempt = 0; attempt < 128; attempt++) {
            const z = standardNormal(random);
            const offset = c * z;
            if (offset <= -1) continue;

            const logV = 3 * Math.log1p(offset);
            const u = random();
            if (u < 1 - 0.0331 * z ** 4 || Math.log(u) < z ** 2 / 2 + d * (logV - Math.expm1(logV))) {
                return (d * scale) * Math.exp(logV);
            }
        }
        throw new RangeError("Could not sample a Gamma duration. Try again or adjust its parameters.");
    }

    function makeDistribution(type, values, label) {
        let mean;
        let variance;
        let sample;

        if (type === "exponential") {
            mean = positiveInput(values[0], `Mean ${label.toLowerCase()}`);
            variance = mean ** 2;
            sample = random => -Math.log1p(-random()) * mean;
        } else if (type === "uniform") {
            const min = numericInput(values[0], `${label} minimum`);
            const max = numericInput(values[1], `${label} maximum`);
            if (min < 0 || max <= min) {
                throw new RangeError(`${label} requires 0 ≤ minimum < maximum.`);
            }
            const width = max - min;
            mean = min + width / 2;
            variance = (width / Math.sqrt(12)) ** 2;
            sample = random => min + width * random();
        } else if (type === "gamma") {
            const shape = positiveInput(values[0], `${label} shape (α)`);
            const scale = positiveInput(values[1], `${label} scale (β)`);
            mean = shape * scale;
            variance = (Math.sqrt(shape) * scale) ** 2;
            sample = random => gammaSample(shape, scale, random);
        } else if (type === "normal") {
            const center = positiveInput(values[0], `${label} Normal mean`);
            const sd = numericInput(values[1], `${label} standard deviation`);
            if (sd < 0) throw new RangeError(`${label} standard deviation must be zero or greater.`);
            [mean, variance] = positiveNormalMoments(center, sd);
            sample = random => positiveNormalSample(center, sd, random);
        } else {
            throw new RangeError(`Select a distribution for ${label.toLowerCase()}.`);
        }

        if (!Number.isFinite(mean) || mean <= 0 || !Number.isFinite(variance)) {
            throw new RangeError(`${label} parameters are outside the supported numeric range.`);
        }
        const squaredVariation = type === "exponential" ? 1 : (Math.sqrt(variance) / mean) ** 2;
        return { mean, variance, squaredVariation, sample };
    }

    function simulateQueue(interarrivals, serviceTimes, serverCount) {
        const servers = Array.from({ length: serverCount }, () => ({ end: 0, busy: 0, intervals: [] }));
        let arrival = 0;
        const customers = serviceTimes.map((service, index) => {
            const interarrival = interarrivals[index];
            arrival += interarrival;
            if (!Number.isFinite(arrival) || interarrival < 0 || !Number.isFinite(service) || service < 0) {
                throw new RangeError("The sampled times are outside the supported numeric range.");
            }

            let serverIndex = servers.findIndex(server => server.end <= arrival);
            if (serverIndex === -1) {
                serverIndex = servers.reduce((earliest, server, candidate) =>
                    server.end < servers[earliest].end ? candidate : earliest, 0);
            }
            const server = servers[serverIndex];
            const start = Math.max(arrival, server.end);
            const end = start + service;
            if (!Number.isFinite(end)) throw new RangeError("The simulation timeline exceeds the supported numeric range.");

            const id = index + 1;
            if (start > server.end) server.intervals.push({ start: server.end, end: start });
            server.intervals.push({ start, end, id });
            server.end = end;
            server.busy += end - start;
            const wait = start - arrival;
            return { id, interarrival, arrival, service, start, end, wait, turnaround: end - arrival, server: serverIndex + 1 };
        });

        const duration = Math.max(...servers.map(server => server.end));
        for (const server of servers) {
            if (server.end < duration) server.intervals.push({ start: server.end, end: duration });
            server.utilization = duration ? server.busy / duration : 0;
        }
        return { customers, servers, duration };
    }

    function steadyState(arrival, service, serverCount) {
        const load = service.mean / arrival.mean;
        const utilization = load / serverCount;
        if (utilization >= 1) {
            throw new RangeError("The queue has no steady state at 100% load or higher. Use a lower arrival rate, faster service, or more servers.");
        }

        // Convert Erlang B to Erlang C without computing factorials or large powers.
        let blocking = 1;
        for (let n = 1; n <= serverCount; n++) {
            const offered = load * blocking;
            blocking = offered / (n + offered);
        }
        const slack = 1 - utilization;
        const waitProbability = blocking / (slack + utilization * blocking);
        // Exact for M/M/c and M/G/1. A variability adjustment for the other models.
        const variability = arrival.squaredVariation / 2 + service.squaredVariation / 2;
        const wait = (waitProbability / slack / serverCount) * service.mean * variability;
        const turnaround = wait + service.mean;
        const queueLength = wait / arrival.mean;
        const systemLength = turnaround / arrival.mean;
        if (![wait, turnaround, queueLength, systemLength].every(Number.isFinite)) {
            throw new RangeError("The calculated results are outside the supported numeric range.");
        }
        return { utilization, wait, turnaround, queueLength, systemLength };
    }

    return { positiveInput, wholeNumber, makeDistribution, simulateQueue, steadyState };
})();
