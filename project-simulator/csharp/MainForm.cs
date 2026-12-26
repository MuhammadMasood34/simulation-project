using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace QueueingSimulator
{
    internal sealed class MainForm : Form
    {
        private readonly TabControl tools = new TabControl();
        private readonly QueuePage simulation = new QueuePage(true);
        private readonly QueuePage calculator = new QueuePage(false);

        public MainForm()
        {
            Text = "Queueing Simulator and Calculator";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1120, 744);
            MinimumSize = new Size(900, 660);
            AutoScaleMode = AutoScaleMode.Font;
            Font = new Font("Segoe UI", 10);
            BackColor = Palette.Background;
            ForeColor = Palette.Ink;

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20, 12, 20, 16), RowCount = 2 };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 74));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.Controls.Add(new Label
            {
                Text = "Queueing Simulator and Calculator", Dock = DockStyle.Fill,
                Font = new Font(Font.FontFamily, 23, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft
            }, 0, 0);

            tools.Dock = DockStyle.Fill;
            tools.TabPages.Add(CreateTab("  Simulator  ", simulation));
            tools.TabPages.Add(CreateTab("  Queueing Calculator  ", calculator));
            tools.SelectedIndexChanged += delegate { AcceptButton = tools.SelectedIndex == 0 ? simulation.RunButton : calculator.RunButton; };
            AcceptButton = simulation.RunButton;
            layout.Controls.Add(tools, 0, 1);
            Controls.Add(layout);
        }

        private static TabPage CreateTab(string name, Control control)
        {
            var tab = new TabPage(name) { BackColor = Palette.Background };
            tab.Controls.Add(control);
            return tab;
        }
    }

    internal static class Palette
    {
        public static readonly Color Background = Color.FromArgb(244, 248, 247);
        public static readonly Color Ink = Color.FromArgb(21, 44, 49);
        public static readonly Color Muted = Color.FromArgb(68, 93, 98);
        public static readonly Color Accent = Color.FromArgb(0, 104, 93);
        public static readonly Color Grid = Color.FromArgb(222, 232, 230);
        public static readonly Color Error = Color.FromArgb(154, 42, 33);
        public static readonly Color Warning = Color.FromArgb(129, 76, 10);
    }

    internal static class Display
    {
        public static double ReadNumber(string raw, string label)
        {
            double value;
            if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value) || !QueueEngine.IsFinite(value))
                throw new ArgumentException(label + " must be a finite number. Use a dot for decimals.");
            return value;
        }

        public static int ReadCount(string raw, string label, int minimum, int maximum)
        {
            double value = ReadNumber(raw, label);
            if (value < minimum || value > maximum || value != Math.Truncate(value))
                throw new ArgumentException(string.Format("{0} must be a whole number from {1} to {2}.", label, minimum, maximum));
            return (int)value;
        }

        public static string Number(double value, bool fixedPrecision = false)
        {
            double abs = Math.Abs(value);
            string format = abs != 0 && (abs < (fixedPrecision ? 0.00005 : 0.0001) || abs >= 1e8)
                ? "0.000e+0" : fixedPrecision ? "0.0000" : "0.####";
            return value.ToString(format, CultureInfo.InvariantCulture);
        }

        public static string Percent(double value)
        {
            return (value * 100).ToString("0.##", CultureInfo.InvariantCulture) + "%";
        }
    }

    internal sealed class QueuePage : UserControl
    {
        private static readonly string[] Models = { "M/M/1", "M/M/C", "M/G/1", "M/G/C", "G/G/1", "G/G/C" };
        private readonly Random random = new Random();
        private readonly bool isSimulation;
        private readonly ComboBox model = new ComboBox { Name = "model", DropDownStyle = ComboBoxStyle.DropDownList, Width = 210 };
        private readonly TextBox customers = new TextBox { Name = "customers", Text = "100", Width = 210 };
        private readonly TextBox servers = new TextBox { Name = "servers", Text = "2", Width = 210 };
        private readonly FlowLayoutPanel serverFields = new FlowLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false,
            FlowDirection = FlowDirection.TopDown, Margin = new Padding(0)
        };
        private readonly Label status = new Label { Name = "status", Dock = DockStyle.Fill, AutoEllipsis = false, TextAlign = ContentAlignment.MiddleLeft };
        private readonly DistributionFields arrivalFields = new DistributionFields("Between arrivals", true);
        private readonly DistributionFields serviceFields = new DistributionFields("Service time", false);
        private readonly Button runButton = new Button { Name = "run", Width = 210, Height = 37, FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false };
        private readonly DataGridView grid = new DataGridView();
        private readonly SimulationVisual timeline = new SimulationVisual(true);
        private readonly SimulationVisual charts = new SimulationVisual(false);
        private readonly Label summary = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };

        public Button RunButton { get { return runButton; } }

        public QueuePage(bool simulation)
        {
            isSimulation = simulation;
            Dock = DockStyle.Fill;
            Padding = new Padding(12);
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.Controls.Add(CreateInputs(), 0, 0);
            layout.Controls.Add(CreateResults(), 1, 0);
            Controls.Add(layout);

            model.Items.AddRange(Models);
            model.SelectedIndexChanged += delegate { ConfigureModel(); };
            customers.TextChanged += delegate { ClearResults(); };
            servers.TextChanged += delegate { ClearResults(); };
            arrivalFields.Changed += delegate { ClearResults(); };
            serviceFields.Changed += delegate { ClearResults(); };
            runButton.Click += delegate { Execute(); };
            model.SelectedIndex = 0;
        }

        private Control CreateInputs()
        {
            var inputs = new FlowLayoutPanel
            {
                Width = 242, Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
                WrapContents = false, AutoScroll = true, Padding = new Padding(8, 4, 12, 0)
            };
            AddField(inputs, new Label(), "Queueing model", model);
            if (isSimulation)
                AddField(inputs, new Label(), "Number of customers (1–1,000)", customers);
            AddField(serverFields, new Label(), isSimulation ? "Number of servers (2–5)" : "Number of servers (1–1,000)", servers);
            inputs.Controls.Add(serverFields);
            inputs.Controls.Add(arrivalFields);
            inputs.Controls.Add(serviceFields);
            runButton.Text = isSimulation ? "Run simulation" : "Calculate steady state";
            runButton.ForeColor = Color.White;
            runButton.BackColor = Palette.Accent;
            runButton.FlatAppearance.BorderSize = 0;
            runButton.Margin = new Padding(0, 11, 0, 12);
            inputs.Controls.Add(runButton);
            inputs.Controls.Add(new Label
            {
                Text = "Use the same unit for all times. Rates are per unit of time.",
                ForeColor = Palette.Muted, Size = new Size(205, 50), Margin = new Padding(0)
            });
            return inputs;
        }

        internal static void AddField(FlowLayoutPanel panel, Label label, string caption, Control input)
        {
            label.Text = caption;
            label.AutoSize = true;
            label.Margin = new Padding(0, 3, 0, 2);
            input.AccessibleName = caption;
            input.Margin = new Padding(0, 0, 0, 7);
            panel.Controls.Add(label);
            panel.Controls.Add(input);
        }

        private Control CreateResults()
        {
            var results = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = isSimulation ? 3 : 2, Padding = new Padding(10, 0, 0, 0) };
            results.RowStyles.Add(new RowStyle(SizeType.Absolute, 47));
            results.Controls.Add(status, 0, 0);
            if (isSimulation)
            {
                results.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
                results.Controls.Add(summary, 0, 1);
            }
            results.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            ConfigureGrid();

            if (isSimulation)
            {
                var views = new TabControl { Dock = DockStyle.Fill, Name = "simulationViews" };
                views.TabPages.Add(new TabPage("Customer schedule"));
                views.TabPages.Add(new TabPage("Service timeline"));
                views.TabPages.Add(new TabPage("Customer charts"));
                views.TabPages[0].Controls.Add(grid);
                views.TabPages[1].Controls.Add(timeline);
                views.TabPages[2].Controls.Add(charts);
                results.Controls.Add(views, 0, 2);
            }
            else
            {
                results.Controls.Add(grid, 0, 1);
            }
            return results;
        }

        private void ConfigureGrid()
        {
            grid.Name = "resultGrid";
            grid.Dock = DockStyle.Fill;
            grid.BackgroundColor = Color.White;
            grid.BorderStyle = BorderStyle.FixedSingle;
            grid.GridColor = Palette.Grid;
            grid.RowHeadersVisible = false;
            grid.ReadOnly = true;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.MultiSelect = false;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            grid.DefaultCellStyle.ForeColor = Palette.Ink;
            grid.AlternatingRowsDefaultCellStyle.BackColor = Palette.Background;
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersDefaultCellStyle.BackColor = Palette.Accent;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            grid.RowTemplate.Height = 30;

            string[] headers = isSimulation
                ? new[] { "Customer", "Gap", "Arrival", "Service", "Start", "Finish", "Wait", "Response", "Turnaround", "Server" }
                : new[] { "Metric", "Value" };
            foreach (string header in headers)
            {
                int index = grid.Columns.Add(header, header);
                grid.Columns[index].SortMode = DataGridViewColumnSortMode.NotSortable;
                grid.Columns[index].MinimumWidth = isSimulation ? 60 : 100;
            }
            if (!isSimulation)
                grid.Columns[0].FillWeight = 170;
        }

        private void ConfigureModel()
        {
            string selected = Models[model.SelectedIndex];
            bool markovianPair = selected.StartsWith("M/M", StringComparison.Ordinal);
            bool multi = selected.EndsWith("C", StringComparison.Ordinal);
            serverFields.Visible = multi;
            arrivalFields.Configure(selected[0] == 'G', !isSimulation && markovianPair);
            serviceFields.Configure(selected[2] == 'G', !isSimulation && markovianPair);
            ClearResults();
        }

        private void ClearResults()
        {
            grid.Rows.Clear();
            summary.Text = "";
            timeline.ShowRun(null);
            charts.ShowRun(null);
            status.ForeColor = Palette.Muted;
            status.Text = isSimulation
                ? "Choose your queue settings, then run a finite simulation."
                : "Enter parameters to calculate the long-run queue metrics.";
        }

        private void Execute()
        {
            ClearResults();
            try
            {
                string selected = Models[model.SelectedIndex];
                int serverCount = selected.EndsWith("C", StringComparison.Ordinal)
                    ? Display.ReadCount(servers.Text, "Number of servers", isSimulation ? 2 : 1, isSimulation ? 5 : 1000)
                    : 1;
                Distribution arrivals = arrivalFields.Read();
                Distribution service = serviceFields.Read();
                if (isSimulation)
                {
                    int count = Display.ReadCount(customers.Text, "Number of customers", 1, 1000);
                    RenderSimulation(QueueEngine.Run(arrivals, service, count, serverCount, random), service.Mean / arrivals.Mean / serverCount);
                }
                else
                {
                    QueueMetrics metrics = QueueEngine.SteadyState(arrivals, service, serverCount);
                    RenderCalculation(selected, arrivals, service, metrics);
                }
            }
            catch (ArgumentException error)
            {
                status.ForeColor = Palette.Error;
                status.Text = error.Message;
            }
        }

        private void RenderSimulation(SimulationRun run, double load)
        {
            status.Text = run.Customers.Length + " customers  •  " + run.Servers.Length + " server(s)  •  Offered load " + Display.Percent(load);
            if (load >= 1)
            {
                status.Text += "\nAt least 100% load. Finite results are shown. A steady state does not exist.";
                status.ForeColor = Palette.Warning;
            }
            summary.Text = string.Format("Average wait   {0}      Average response   {0}      Average turnaround   {1}",
                Display.Number(run.AverageWait), Display.Number(run.AverageTurnaround));
            foreach (Customer c in run.Customers)
            {
                grid.Rows.Add(c.Id, Display.Number(c.Interarrival), Display.Number(c.Arrival), Display.Number(c.Service),
                    Display.Number(c.Start), Display.Number(c.Finish), Display.Number(c.Wait), Display.Number(c.Wait),
                    Display.Number(c.Turnaround), c.Server);
            }
            grid.ClearSelection();
            timeline.ShowRun(run);
            charts.ShowRun(run);
        }

        private void RenderCalculation(string selected, Distribution arrivals, Distribution service, QueueMetrics metrics)
        {
            bool exact = selected == "M/M/1" || selected == "M/M/C" || selected == "M/G/1";
            status.Text = selected + (exact ? "  •  Exact steady-state results" : "  •  Steady-state estimates");
            AddMetric("Mean time between arrivals", arrivals.Mean);
            AddMetric("Mean service time", service.Mean);
            AddMetric("Interarrival variance", arrivals.Variance);
            AddMetric("Service variance", service.Variance);
            grid.Rows.Add("Utilization", Display.Number(metrics.Utilization, true) + "  (" + Display.Percent(metrics.Utilization) + ")");
            AddMetric("Average queue wait (Wq)", metrics.Wait);
            AddMetric("Average turnaround (W)", metrics.Turnaround);
            AddMetric("Average customers waiting (Lq)", metrics.QueueLength);
            AddMetric("Average customers in system (L)", metrics.SystemLength);
            grid.ClearSelection();
        }

        private void AddMetric(string label, double value)
        {
            grid.Rows.Add(label, Display.Number(value, true));
        }
    }

    internal sealed class DistributionFields : FlowLayoutPanel
    {
        private readonly string title;
        private readonly bool isArrival;
        private readonly Label typeLabel = new Label();
        private readonly Label firstLabel = new Label();
        private readonly Label secondLabel = new Label();
        private readonly ComboBox type = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 210 };
        private readonly TextBox first = new TextBox { Width = 210 };
        private readonly TextBox second = new TextBox { Width = 210 };
        private readonly string[][] saved = new string[5][];
        private bool configuring, general, useRate;
        private int previous = -1;

        public event EventHandler Changed;

        public DistributionFields(string title, bool isArrival)
        {
            this.title = title;
            this.isArrival = isArrival;
            Name = isArrival ? "arrivalFields" : "serviceFields";
            first.Name = "first";
            second.Name = "second";
            type.Name = "distribution";
            Width = 212;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Margin = new Padding(0);
            FlowDirection = FlowDirection.TopDown;
            WrapContents = false;
            type.Items.AddRange(new[] { "Uniform", "Gamma", "Positive Normal" });
            type.SelectedIndex = 0;
            QueuePage.AddField(this, typeLabel, title + " distribution", type);
            QueuePage.AddField(this, firstLabel, "First parameter", first);
            QueuePage.AddField(this, secondLabel, "Second parameter", second);
            type.SelectedIndexChanged += delegate { Configure(general, useRate); RaiseChanged(); };
            first.TextChanged += delegate { RaiseChanged(); };
            second.TextChanged += delegate { RaiseChanged(); };
        }

        public void Configure(bool general, bool useRate)
        {
            this.general = general;
            this.useRate = useRate;
            int key = general ? type.SelectedIndex + 2 : useRate ? 1 : 0;
            configuring = true;
            type.Visible = typeLabel.Visible = general;
            second.Visible = secondLabel.Visible = general;

            string[] captions = null;
            string[] defaults = null;
            switch (key)
            {
                case 0:
                    captions = new[] { isArrival ? "Mean time between arrivals" : "Mean service time", "" };
                    defaults = new[] { isArrival ? "3" : "1", "" };
                    break;
                case 1:
                    captions = new[] { isArrival ? "Arrival rate (λ)" : "Service rate per server (μ)", "" };
                    defaults = new[] { isArrival ? "3" : "6", "" };
                    break;
                case 2:
                    captions = new[] { title + " minimum", title + " maximum" };
                    defaults = isArrival ? new[] { "1", "5" } : new[] { "0.5", "1.5" };
                    break;
                case 3:
                    captions = new[] { title + " shape (α)", title + " scale (β)" };
                    defaults = new[] { "2", isArrival ? "1.5" : "0.5" };
                    break;
                case 4:
                    captions = new[] { title + " Normal mean", title + " standard deviation" };
                    defaults = new[] { isArrival ? "3" : "1", "0.5" };
                    break;
            }
            firstLabel.Text = first.AccessibleName = captions[0];
            secondLabel.Text = second.AccessibleName = captions[1];
            if (previous != key)
            {
                if (previous >= 0)
                    saved[previous] = new[] { first.Text, second.Text };
                string[] values = saved[key] ?? defaults;
                first.Text = values[0];
                second.Text = values[1];
                previous = key;
            }
            configuring = false;
        }

        public Distribution Read()
        {
            double value = Display.ReadNumber(first.Text, firstLabel.Text);
            if (useRate)
            {
                if (value <= 0)
                    throw new ArgumentException(firstLabel.Text + " must be greater than zero.");
                value = 1 / value;
            }
            double secondValue = general ? Display.ReadNumber(second.Text, secondLabel.Text) : 0;
            DistributionKind kind = general ? (DistributionKind)(type.SelectedIndex + 1) : DistributionKind.Exponential;
            return Distribution.Create(kind, value, secondValue, title);
        }

        private void RaiseChanged()
        {
            if (!configuring && Changed != null)
                Changed(this, EventArgs.Empty);
        }
    }
}
