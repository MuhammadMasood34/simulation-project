# Queueing Simulator and Calculator

This browser project demonstrates how customers arrive, wait, and receive service in a queue. It models situations such as a bank with multiple tellers or a shop with one checkout. Open [main.html](main.html) in a modern browser. The project runs locally without a build step or internet connection.

The [C# Windows desktop version](csharp/README.md) includes a ready-to-run executable. The [BSCS 506 project report](Queueing%20Simulator%20Report.pdf) covers both workflows and includes the process flow diagram and C# source screenshots.

## Two ways to study a queue

| Tool | What to enter | What you get |
| --- | --- | --- |
| **Simulator** | A model, a customer count, the server count for multi-server models, and time-distribution parameters | A random customer-by-customer schedule, server timelines, utilization, and charts |
| **Queuing Calculator** | The model's rates or time-distribution parameters | Theoretical or approximate long-run averages for a stable queue |

The six models are **M/M/1**, **M/M/C**, **M/G/1**, **M/G/C**, **G/G/1**, and **G/G/C**. The first letter describes the gaps between arrivals. The second describes service times. **M** uses exponential times. **G** lets you choose Uniform, Gamma, or Positive Normal. **1** means one server and **C** means multiple servers.

- Use one time unit throughout a run. If times are in minutes, rates are customers per minute.
- For Gamma, enter shape α and scale β. The mean is α × β. For Positive Normal, the inputs describe the parent Normal distribution. The simulator draws only positive times, and the calculator uses the moments of that positive portion. [Truncated normal reference](https://people.math.sc.edu/Burkardt/py_src/truncated_normal/truncated_normal.html)
- The simulator defaults to 100 customers, accepts 1–1,000, and supports 2–5 servers in multi-server mode. The multi-server calculator accepts 1–1,000 servers.
- The calculator uses exact steady-state formulas for M/M/1, M/M/C, and M/G/1. It estimates queue metrics for M/G/C, G/G/1, and G/G/C.

## How the simulator works

1. Customer 1 arrives at time zero. Each following arrival adds a randomly sampled gap to the previous arrival time.
2. The next customer takes an idle server if one is available. Otherwise, they wait for the earliest available server.
3. The schedule records arrival, start, and finish times for every customer. It then calculates the averages and draws the charts.

| Metric | Calculation |
| --- | --- |
| Wait time | Service start − arrival |
| Response time in this simulator | Service start − arrival |
| Turnaround time | Service finish − arrival |
| Observed utilization of each server | Its busy time ÷ the time from zero to the last customer’s finish |

For example, a customer arrives at time 3, starts service at time 5, and finishes at time 7. Their wait is **2**, their service time is **2**, and their turnaround is **4**.

## Demo inputs

- **Simulator → M/M/1**. A mean time between arrivals of **3** and mean service time of **1** give a stable queue. Run it twice to see the variation in sample averages.
- **Simulator → M/M/1**. Mean times of **3** and **45** give an offered load of **1500%**. Waiting times tend to build up. The simulator shows one finite run with a warning.
- **Queuing Calculator → M/M/1**. An arrival rate of **3** and service rate of **6** give utilization **0.5000** (50%), average queue wait **0.1667**, and average turnaround **0.3333** time units. An arrival rate of **3** and service rate of **3** produces a stability warning. [M/M/1 reference](https://homepages.ecs.vuw.ac.nz/~schukova/SCIE201/Lectures/Lecture9_final2018.html)
- **Invalid input**. A blank, malformed, negative, or otherwise invalid field produces an explanation. A valid zero depends on the field. For example, Uniform can start at zero, but a mean service time must be positive.

## Project files

- [main.html](main.html) opens both tools.
- [index.html](index.html) and [index.js](index.js) handle simulator inputs and output.
- [main.js](main.js) connects the six calculator pages to the shared math.
- [queue-core.js](queue-core.js) validates values, samples distributions, schedules customers, and computes queue metrics.
- [skills.md](skills.md) describes the repository’s coding and verification practices.
