# Queueing Simulator and Calculator in C#

Open **QueueingSimulator.exe** on Windows with .NET Framework 4.8. The application runs locally and has no third-party dependencies.

To rebuild, run `powershell -ExecutionPolicy Bypass -File .\build.ps1` from this folder. The script uses the compiler shipped with Windows .NET Framework and writes the executable beside the source. You can also open **QueueingSimulator.csproj** in Visual Studio with the .NET desktop development workload and .NET Framework 4.8 targeting pack.

## Simulator

Select M/M/1, M/M/C, M/G/1, M/G/C, G/G/1, or G/G/C. Enter 1–1,000 customers and, for a multi-server model, 2–5 servers. **M** uses an exponential duration with an entered mean. **G** offers Uniform, Gamma using shape and scale, and Positive Normal. A Positive Normal standard deviation of zero gives a constant duration.

Run the simulation and switch between the customer schedule, service timeline, and customer charts. Customer 1 arrives at time zero. The schedule processes first-come, first-served and reports wait, response, and turnaround in the entered time unit. In this model, response is the time until service starts, so it equals wait. Each server's utilization divides busy time by the overall simulation duration.

## Queueing Calculator

Select the same six models and enter 1–1,000 servers for multi-server formulas. M/M models take arrival and per-server service rates. M/G models take the mean time between arrivals and a general service distribution. G/G models take general distributions for both. Use a consistent unit throughout and enter decimals with a dot.

The calculator gives exact steady-state metrics for M/M/1, M/M/C, and M/G/1, and variability-adjusted estimates for M/G/C, G/G/1, and G/G/C. It reports a stability error at an offered load of 100% or higher. The simulator can still display a finite run at these loads.

For a calculator check, enter M/M/1 with arrival rate **3** and service rate **6**. Utilization is **50%**, average queue wait is **0.1667**, and average turnaround is **0.3333**.

The project report is [Queueing Simulator Report.pdf](../Queueing%20Simulator%20Report.pdf).
