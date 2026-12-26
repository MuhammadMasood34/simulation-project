using System;
using System.Collections.Generic;

namespace QueueingSimulator
{
    internal enum DistributionKind { Exponential, Uniform, Gamma, PositiveNormal }

    internal sealed class Distribution
    {
        public double Mean { get; private set; }
        public double Variance { get; private set; }
        public double SquaredVariation { get; private set; }
        public Func<Random, double> Sample { get; private set; }

        private Distribution(double mean, double variance, double squaredVariation, Func<Random, double> sample, string label)
        {
            if (!QueueEngine.IsFinite(mean) || mean <= 0 || !QueueEngine.IsFinite(variance))
                throw new ArgumentException(label + " parameters are outside the supported numeric range.");

            Mean = mean;
            Variance = variance;
            SquaredVariation = squaredVariation;
            Sample = sample;
        }

        public static Distribution Create(DistributionKind kind, double first, double second, string label)
        {
            if (!QueueEngine.IsFinite(first) || !QueueEngine.IsFinite(second))
                throw new ArgumentException(label + " parameters must be finite numbers.");

            double mean;
            double variance;
            Func<Random, double> sample;
            switch (kind)
            {
                case DistributionKind.Exponential:
                    if (first <= 0)
                        throw new ArgumentException(label + " mean must be greater than zero.");
                    mean = first;
                    variance = first * first;
                    sample = random => -LogOnePlus(-random.NextDouble()) * first;
                    break;
                case DistributionKind.Uniform:
                    if (first < 0 || second <= first)
                        throw new ArgumentException(label + " requires 0 ≤ minimum < maximum.");
                    double width = second - first;
                    mean = first + width / 2;
                    variance = Square(width / Math.Sqrt(12));
                    sample = random => first + width * random.NextDouble();
                    break;
                case DistributionKind.Gamma:
                    if (first <= 0 || second <= 0)
                        throw new ArgumentException(label + " shape and scale must be greater than zero.");
                    mean = first * second;
                    variance = Square(Math.Sqrt(first) * second);
                    sample = random => Gamma(first, second, random);
                    break;
                case DistributionKind.PositiveNormal:
                    if (first <= 0 || second < 0)
                        throw new ArgumentException(label + " Normal mean must be positive and its standard deviation zero or greater.");
                    PositiveNormalMoments(first, second, out mean, out variance);
                    sample = random => PositiveNormal(first, second, random);
                    break;
                default:
                    throw new ArgumentOutOfRangeException("kind");
            }

            double squaredVariation = kind == DistributionKind.Exponential ? 1 : Square(Math.Sqrt(variance) / mean);
            return new Distribution(mean, variance, squaredVariation, sample, label);
        }

        private static double Square(double value)
        {
            return value * value;
        }

        private static double LogOnePlus(double value)
        {
            double sum = 1 + value;
            return sum == 1 ? value : Math.Log(sum) - ((sum - 1) - value) / sum;
        }

        private static double StandardNormal(Random random)
        {
            double radius = Math.Sqrt(-2 * LogOnePlus(-random.NextDouble()));
            return radius * Math.Cos(2 * Math.PI * random.NextDouble());
        }

        // Moments of the parent Normal conditioned on a duration above zero.
        private static void PositiveNormalMoments(double center, double sd, out double mean, out double variance)
        {
            if (sd == 0 || center / sd > 9)
            {
                mean = center;
                variance = Square(sd);
                return;
            }

            double z = center / sd;
            double density = Math.Exp(-Square(z) / 2) / Math.Sqrt(2 * Math.PI);
            double t = 1 / (1 + 0.2316419 * z);
            double tail = density * t * (0.319381530 + t * (-0.356563782 +
                t * (1.781477937 + t * (-1.821255978 + t * 1.330274429))));
            double adjustment = density / (1 - tail);
            mean = center + sd * adjustment;
            variance = Square(sd * Math.Sqrt(1 - z * adjustment - Square(adjustment)));
        }

        private static double PositiveNormal(double center, double sd, Random random)
        {
            if (sd == 0)
                return center;

            for (int attempt = 0; attempt < 128; attempt++)
            {
                double value = center + sd * StandardNormal(random);
                if (value > 0)
                    return value;
            }

            throw new ArgumentException("Could not sample a positive Normal duration. Try again or adjust its parameters.");
        }

        // Marsaglia–Tsang sampling with a shape boost for shapes below one.
        private static double Gamma(double shape, double scale, Random random)
        {
            if (shape < 1)
                return Gamma(shape + 1, scale, random) * Math.Exp(LogOnePlus(-random.NextDouble()) / shape);

            double d = shape - 1.0 / 3;
            double c = 1 / (3 * Math.Sqrt(d));
            for (int attempt = 0; attempt < 128; attempt++)
            {
                double z = StandardNormal(random);
                double offset = c * z;
                if (offset <= -1)
                    continue;

                double logV = 3 * LogOnePlus(offset);
                double u = random.NextDouble();
                // Stable expansion of logV - (exp(logV) - 1) close to zero.
                double correction = Math.Abs(logV) < 0.001
                    ? -Square(logV) * (0.5 + logV * (1.0 / 6 + logV / 24))
                    : logV - (Math.Exp(logV) - 1);
                if (u < 1 - 0.0331 * Square(Square(z)) || Math.Log(u) < Square(z) / 2 + d * correction)
                    return (d * scale) * Math.Exp(logV);
            }

            throw new ArgumentException("Could not sample a Gamma duration. Try again or adjust its parameters.");
        }
    }

    internal sealed class Customer
    {
        public int Id, Server;
        public double Interarrival, Arrival, Service, Start, Finish;
        public double Wait { get { return Start - Arrival; } }
        public double Turnaround { get { return Finish - Arrival; } }
    }

    internal sealed class Interval
    {
        public readonly double Start, Finish;
        public readonly int CustomerId;

        public Interval(double start, double finish, int customerId)
        {
            Start = start;
            Finish = finish;
            CustomerId = customerId;
        }
    }

    internal sealed class Server
    {
        public double Finish, Busy, Utilization;
        public readonly List<Interval> Intervals = new List<Interval>();
    }

    internal sealed class SimulationRun
    {
        public Customer[] Customers;
        public Server[] Servers;
        public double Duration, AverageWait, AverageTurnaround;
    }

    internal sealed class QueueMetrics
    {
        public double Utilization, Wait, Turnaround, QueueLength, SystemLength;
    }

    internal static class QueueEngine
    {
        public static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        public static SimulationRun Run(Distribution arrivals, Distribution service, int count, int servers, Random random)
        {
            if (count < 1 || count > 1000)
                throw new ArgumentOutOfRangeException("count");

            var gaps = new double[count];
            var durations = new double[count];
            for (int index = 1; index < count; index++)
                gaps[index] = arrivals.Sample(random);
            for (int index = 0; index < count; index++)
                durations[index] = service.Sample(random);

            return Schedule(gaps, durations, servers);
        }

        public static SimulationRun Schedule(double[] gaps, double[] durations, int serverCount)
        {
            if (gaps.Length != durations.Length || gaps.Length == 0 || serverCount < 1 || serverCount > 5)
                throw new ArgumentException("The simulation requires matching customer times and 1–5 servers.");

            var run = new SimulationRun
            {
                Customers = new Customer[durations.Length],
                Servers = new Server[serverCount]
            };
            for (int index = 0; index < serverCount; index++)
                run.Servers[index] = new Server();

            double arrival = 0;
            for (int index = 0; index < durations.Length; index++)
            {
                double gap = gaps[index];
                double service = durations[index];
                arrival += gap;
                if (gap < 0 || !IsFinite(arrival) || service < 0 || !IsFinite(service))
                    throw new ArgumentException("The sampled times are outside the supported numeric range.");

                int serverIndex = SelectServer(run.Servers, arrival);
                Server server = run.Servers[serverIndex];
                double start = Math.Max(arrival, server.Finish);
                double finish = start + service;
                if (!IsFinite(finish))
                    throw new ArgumentException("The simulation timeline exceeds the supported numeric range.");

                var customer = new Customer
                {
                    Id = index + 1, Server = serverIndex + 1, Interarrival = gap,
                    Arrival = arrival, Service = service, Start = start, Finish = finish
                };
                run.Customers[index] = customer;
                if (start > server.Finish)
                    server.Intervals.Add(new Interval(server.Finish, start, 0));
                server.Intervals.Add(new Interval(start, finish, customer.Id));
                server.Finish = finish;
                server.Busy += finish - start;
                run.Duration = Math.Max(run.Duration, finish);
                run.AverageWait += (customer.Wait - run.AverageWait) / customer.Id;
                run.AverageTurnaround += (customer.Turnaround - run.AverageTurnaround) / customer.Id;
            }

            foreach (Server server in run.Servers)
            {
                if (server.Finish < run.Duration)
                    server.Intervals.Add(new Interval(server.Finish, run.Duration, 0));
                server.Utilization = run.Duration > 0 ? server.Busy / run.Duration : 0;
            }
            return run;
        }

        private static int SelectServer(Server[] servers, double arrival)
        {
            int earliest = 0;
            for (int index = 0; index < servers.Length; index++)
            {
                if (servers[index].Finish <= arrival)
                    return index;
                if (servers[index].Finish < servers[earliest].Finish)
                    earliest = index;
            }
            return earliest;
        }

        public static QueueMetrics SteadyState(Distribution arrivals, Distribution service, int serverCount)
        {
            if (serverCount < 1 || serverCount > 1000)
                throw new ArgumentOutOfRangeException("serverCount");

            double load = service.Mean / arrivals.Mean;
            double utilization = load / serverCount;
            if (utilization >= 1)
                throw new ArgumentException("The queue has no steady state at 100% load or higher. Use a lower arrival rate, faster service, or more servers.");

            // Convert Erlang B to Erlang C without factorials or large powers.
            double blocking = 1;
            for (int activeServers = 1; activeServers <= serverCount; activeServers++)
            {
                double offered = load * blocking;
                blocking = offered / (activeServers + offered);
            }

            double slack = 1 - utilization;
            double waitProbability = blocking / (slack + utilization * blocking);
            // Exact for M/M/C and M/G/1. Apply a variability adjustment elsewhere.
            double variability = arrivals.SquaredVariation / 2 + service.SquaredVariation / 2;
            double wait = (waitProbability / slack / serverCount) * service.Mean * variability;
            double turnaround = wait + service.Mean;
            double queueLength = wait / arrivals.Mean;
            double systemLength = turnaround / arrivals.Mean;
            if (!IsFinite(wait) || !IsFinite(turnaround) || !IsFinite(queueLength) || !IsFinite(systemLength))
                throw new ArgumentException("The calculated results are outside the supported numeric range.");

            return new QueueMetrics
            {
                Utilization = utilization, Wait = wait, Turnaround = turnaround,
                QueueLength = queueLength, SystemLength = systemLength
            };
        }
    }
}
