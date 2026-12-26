using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace QueueingSimulator
{
    internal sealed class SimulationVisual : Control
    {
        private static readonly Color[] CustomerColors =
        {
            Color.FromArgb(0, 116, 106), Color.FromArgb(51, 104, 170), Color.FromArgb(131, 77, 148),
            Color.FromArgb(176, 78, 52), Color.FromArgb(44, 129, 72), Color.FromArgb(169, 109, 30),
            Color.FromArgb(99, 84, 179), Color.FromArgb(24, 116, 148)
        };
        private static readonly string[] Titles = { "Arrival time", "Wait time", "Response time", "Turnaround time" };
        private readonly bool timeline;
        private readonly ToolTip toolTip = new ToolTip();
        private SimulationRun run;
        private string currentTip;

        public SimulationVisual(bool timeline)
        {
            this.timeline = timeline;
            Dock = DockStyle.Fill;
            BackColor = Color.White;
            DoubleBuffered = true;
            ResizeRedraw = true;
            AccessibleName = timeline ? "Server service timeline and utilization" : "Customer time charts";
        }

        public void ShowRun(SimulationRun result)
        {
            run = result;
            ChangeTip(null);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (run == null)
            {
                Write(e.Graphics, "Run the simulation to see results here.", 16, 18, Palette.Muted);
                return;
            }

            if (timeline)
                PaintTimeline(e.Graphics);
            else
                PaintCharts(e.Graphics);
        }

        private void PaintTimeline(Graphics graphics)
        {
            const int left = 137;
            const int top = 51;
            const int rowHeight = 55;
            int width = Math.Max(1, ClientSize.Width - left - 38);
            Write(graphics, "Time units from the first arrival", left, 12, Palette.Muted);
            for (int index = 0; index < run.Servers.Length; index++)
            {
                Server server = run.Servers[index];
                int y = top + index * rowHeight;
                Write(graphics, "Server " + (index + 1), 12, y, Palette.Ink);
                Write(graphics, Display.Percent(server.Utilization) + " busy", 12, y + 23, Palette.Muted);
                graphics.FillRectangle(SystemBrushes.Control, left, y, width, 24);
                if (run.Duration == 0)
                    continue;
                foreach (Interval interval in server.Intervals)
                {
                    float start = left + (float)(interval.Start / run.Duration * width);
                    float end = left + (float)(interval.Finish / run.Duration * width);
                    if (interval.CustomerId != 0 && end > start)
                    {
                        using (var brush = new SolidBrush(ColorFor(interval.CustomerId)))
                            graphics.FillRectangle(brush, start, y, end - start, 24);
                        string id = interval.CustomerId.ToString();
                        int labelWidth = TextRenderer.MeasureText(id, Font).Width;
                        if (end - start > labelWidth + 4)
                            Write(graphics, id, (int)((start + end - labelWidth) / 2), y + 2, Color.White);
                    }
                }
            }

            int bottom = top + run.Servers.Length * rowHeight;
            for (int tick = 0; tick <= (run.Duration > 0 ? 4 : 0); tick++)
            {
                int x = left + tick * width / 4;
                graphics.DrawLine(Pens.LightGray, x, bottom - 18, x, bottom - 8);
                string label = Display.Number(run.Duration * (tick / 4.0));
                Write(graphics, label, x - (tick == 0 ? 0 : TextRenderer.MeasureText(label, Font).Width / 2), bottom - 5, Palette.Muted);
            }
            Write(graphics, "Gray denotes idle time. Colored blocks show customer service.", left, bottom + 24, Palette.Muted);
        }

        private void PaintCharts(Graphics graphics)
        {
            int slot = Math.Max(1, ClientSize.Height / Titles.Length);
            int left = 92;
            int width = Math.Max(1, ClientSize.Width - left - 35);
            int plotHeight = Math.Max(1, slot - 50);
            int count = run.Customers.Length;
            for (int metric = 0; metric < Titles.Length; metric++)
            {
                int top = metric * slot;
                int bottom = top + 27 + plotHeight;
                double maximum = run.Customers.Max(c => Metric(c, metric));
                Write(graphics, Titles[metric] + " (time units)", 12, top + 5, Palette.Ink);
                for (int tick = 0; tick <= (maximum == 0 ? 0 : 2); tick++)
                {
                    int y = bottom - tick * plotHeight / 2;
                    graphics.DrawLine(Pens.Gainsboro, left, y, left + width, y);
                    Write(graphics, Display.Number(maximum * (tick / 2.0)), 12, y - 9, Palette.Muted);
                }

                if (metric == 0)
                {
                    var points = run.Customers.Select((customer, index) => new PointF(
                        left + width * ((float)index / Math.Max(1, count - 1)),
                        bottom - (float)(maximum == 0 ? 0 : customer.Arrival / maximum) * plotHeight)).ToArray();
                    using (var pen = new Pen(Palette.Accent, 2))
                    {
                        graphics.SmoothingMode = SmoothingMode.AntiAlias;
                        if (count > 1)
                            graphics.DrawLines(pen, points);
                        else
                            graphics.DrawEllipse(pen, points[0].X - 2, points[0].Y - 2, 4, 4);
                        graphics.SmoothingMode = SmoothingMode.Default;
                    }
                }
                else
                {
                    float column = (float)width / count;
                    for (int index = 0; index < count; index++)
                    {
                        Customer customer = run.Customers[index];
                        float height = (float)(maximum == 0 ? 0 : Metric(customer, metric) / maximum) * plotHeight;
                        if (height > 0)
                        {
                            using (var brush = new SolidBrush(ColorFor(customer.Id)))
                                graphics.FillRectangle(brush, left + index * column, bottom - Math.Max(1, height),
                                    Math.Max(1, column * 0.83f), Math.Max(1, height));
                        }
                    }
                }
                Write(graphics, "Customer 1", left, bottom + 2, Palette.Muted);
                if (count > 1)
                {
                    string last = "Customer " + count;
                    Write(graphics, last, left + width - TextRenderer.MeasureText(last, Font).Width, bottom + 2, Palette.Muted);
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (run == null)
                return;
            ChangeTip(timeline ? TimelineTip(e.Location) : ChartTip(e.Location));
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            ChangeTip(null);
            base.OnMouseLeave(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                toolTip.Dispose();
            base.Dispose(disposing);
        }

        private string TimelineTip(Point point)
        {
            int width = Math.Max(1, ClientSize.Width - 175);
            int y = point.Y - 51;
            if (run.Duration == 0 || y < 0 || y / 55 >= run.Servers.Length || y % 55 >= 24
                || point.X < 137 || point.X > 137 + width)
                return null;
            double time = (double)(point.X - 137) / width * run.Duration;
            foreach (Interval interval in run.Servers[y / 55].Intervals)
            {
                if (interval.Start <= time && time < interval.Finish)
                {
                    string label = interval.CustomerId == 0 ? "Idle" : "Customer " + interval.CustomerId;
                    return label + "  •  " + Display.Number(interval.Start) + "–" + Display.Number(interval.Finish);
                }
            }
            return null;
        }

        private string ChartTip(Point point)
        {
            int slot = Math.Max(1, ClientSize.Height / Titles.Length);
            int metric = point.Y / slot;
            int width = Math.Max(1, ClientSize.Width - 127);
            double position = (double)(point.X - 92) / width;
            if (metric >= Titles.Length || position < 0 || position > 1)
                return null;
            int count = run.Customers.Length;
            int index = metric == 0
                ? (int)Math.Round(position * (count - 1))
                : Math.Min(count - 1, (int)(position * count));
            Customer customer = run.Customers[index];
            return "Customer " + customer.Id + "  •  " + Titles[metric] + " " + Display.Number(Metric(customer, metric));
        }

        private void ChangeTip(string tip)
        {
            if (tip == currentTip)
                return;
            currentTip = tip;
            toolTip.SetToolTip(this, tip ?? "");
        }

        private static double Metric(Customer customer, int metric)
        {
            if (metric == 0)
                return customer.Arrival;
            return metric == 3 ? customer.Turnaround : customer.Wait;
        }

        private static Color ColorFor(int customerId)
        {
            return CustomerColors[(customerId - 1) % CustomerColors.Length];
        }

        private void Write(Graphics graphics, string text, int x, int y, Color color)
        {
            TextRenderer.DrawText(graphics, text, Font, new Point(x, y), color, TextFormatFlags.NoPrefix);
        }
    }
}
