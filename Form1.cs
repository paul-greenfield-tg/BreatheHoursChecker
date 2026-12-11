using CredentialManagement;
using Microsoft.Playwright;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Text.Json;

namespace BreatheHoursChecker;

public partial class Form1 : Form
{
    private const string LoginUrl = "https://hr.breathehr.com/login";
    private const string TimesheetUrl = "https://rota.breathehr.com/app/employee-dashboard/my-timesheet";
    private const string CredentialTarget = "BreatheHoursChecker.BreatheHR";
    private const string CreditRecorded = "Recorded";
    private const string CreditNotCounted = "Not counted";
    private const string CreditNormalDay = "Normal day (7h 30m)";
    private const string CreditCustom = "Custom";
    private const string CreditTodayEstimate = "Today's estimate";
    private static readonly TimeSpan AssumedPendingDay = TimeSpan.FromHours(7.5);
    private static readonly TimeSpan LunchBreak = TimeSpan.FromMinutes(30);

    private TextBox txtEmail = null!;
    private TextBox txtPassword = null!;
    private Button btnCheck = null!;
    private TextBox txtOutput = null!;
    private CheckBox chkHeadless = null!;
    private CheckBox chkRememberPassword = null!;
    private DataGridView gridShifts = null!;
    private DateTimePicker timeTodayStart = null!;
    private Label lblSuggestedEnd = null!;
    private Button btnRecalculate = null!;

    private List<TimesheetShift> currentShifts = new();
    private bool isPopulatingShiftGrid;

    private readonly string settingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "BreatheHoursChecker",
        "settings.json"
    );

    private AppSettings appSettings = new();

    public Form1()
    {
        InitializeComponent();
        BuildForm();
    }

    private void BuildForm()
    {
        Text = "Breathe Hours Checker";
        MinimumSize = new Size(700, 560);
        Size = new Size(950, 760);
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;

        // Keep the initial window inside the usable desktop on smaller laptops.
        var workingArea = Screen.FromControl(this).WorkingArea;
        Size = new Size(
            Math.Min(950, Math.Max(MinimumSize.Width, workingArea.Width - 60)),
            Math.Min(760, Math.Max(MinimumSize.Height, workingArea.Height - 60)));

        var mainLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            ColumnCount = 1,
            RowCount = 5
        };
        mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 42F));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 58F));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var loginLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 3,
            RowCount = 5,
            Margin = new Padding(0, 0, 0, 12)
        };
        loginLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        loginLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        loginLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var lblEmail = new Label
        {
            Text = "Email",
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 7, 14, 7)
        };

        txtEmail = new TextBox
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 4, 12, 4)
        };

        var lblPassword = new Label
        {
            Text = "Password",
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 7, 14, 7)
        };

        txtPassword = new TextBox
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 4, 12, 4),
            UseSystemPasswordChar = true
        };

        txtPassword.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;

                if (btnCheck.Enabled)
                    btnCheck.PerformClick();
            }
        };

        chkRememberPassword = new CheckBox
        {
            Text = "Remember password securely on this computer",
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 6, 12, 2)
        };

        chkRememberPassword.CheckedChanged += (_, _) =>
        {
            if (chkRememberPassword.Checked)
                return;

            DeleteSavedCredential();
            appSettings.RememberPassword = false;
            SaveSettings();
        };

        chkHeadless = new CheckBox
        {
            Text = "Run browser hidden",
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 6, 12, 6),
            Checked = true
        };

        btnCheck = new Button
        {
            Text = "Check this week's hours",
            AutoSize = true,
            MinimumSize = new Size(200, 34),
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 5, 0, 5)
        };

        btnCheck.Click += btnCheck_Click;

        gridShifts = new DataGridView
        {
            Dock = DockStyle.Fill,
            MinimumSize = new Size(0, 120),
            Margin = new Padding(0, 0, 0, 12),
            AllowUserToAddRows = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            RowHeadersVisible = false
        };

        gridShifts.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Date",
            HeaderText = "Date",
            ReadOnly = true
        });
        gridShifts.Columns.Add("Start", "Start");
        gridShifts.Columns.Add("End", "End");
        gridShifts.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Status",
            HeaderText = "Status",
            ReadOnly = true
        });

        var creditModeColumn = new DataGridViewComboBoxColumn
        {
            Name = "CreditMode",
            HeaderText = "Count missing day as",
            FlatStyle = FlatStyle.Flat
        };
        creditModeColumn.Items.AddRange(
            CreditRecorded,
            CreditNotCounted,
            CreditNormalDay,
            CreditCustom,
            CreditTodayEstimate);
        gridShifts.Columns.Add(creditModeColumn);
        gridShifts.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "CreditedHours",
            HeaderText = "Credited hours"
        });

        gridShifts.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (gridShifts.IsCurrentCellDirty &&
                gridShifts.CurrentCell?.OwningColumn?.Name == "CreditMode")
            {
                gridShifts.CommitEdit(DataGridViewDataErrorContexts.Commit);
            }
        };

        gridShifts.CellValueChanged += (_, e) =>
        {
            if (isPopulatingShiftGrid || e.RowIndex < 0)
                return;

            if (gridShifts.Columns[e.ColumnIndex].Name == "CreditMode")
                UpdateMissingDayCreditControls(gridShifts.Rows[e.RowIndex]);

            RecalculateFromInputs();
        };

        gridShifts.CellEndEdit += (_, _) => RecalculateFromInputs();
        gridShifts.DataError += (_, e) => e.ThrowException = false;

        var calculationLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 4,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 10)
        };
        calculationLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        calculationLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110F));
        calculationLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        calculationLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        var lblTodayStart = new Label
        {
            Text = "Today's start time",
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 7, 10, 7)
        };

        timeTodayStart = new DateTimePicker
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 4, 10, 4),
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "HH:mm",
            ShowUpDown = true,
            Value = DateTime.Today.AddHours(8.5)
        };

        timeTodayStart.ValueChanged += (_, _) => RecalculateFromInputs();

        btnRecalculate = new Button
        {
            Text = "Recalculate",
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 3, 16, 3)
        };

        btnRecalculate.Click += (_, _) => RecalculateFromInputs();

        lblSuggestedEnd = new Label
        {
            Text = "Suggested finish: -",
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 7, 0, 7)
        };

        txtOutput = new TextBox
        {
            Dock = DockStyle.Fill,
            MinimumSize = new Size(0, 140),
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            ReadOnly = true,
            Font = new Font("Consolas", 10)
        };

        const string sourceUrl = "https://github.com/paul-greenfield-tg/BreatheHoursChecker";
        var privacyNotice = new LinkLabel
        {
            Text = $"Your password is only sent to Breathe for sign-in and is never shared elsewhere. " +
                   $"If remembered, it is stored securely in Windows Credential Manager. View source: {sourceUrl}",
            AutoSize = true,
            MaximumSize = new Size(900, 0),
            Font = new Font(Font.FontFamily, 8.5F),
            Margin = new Padding(0, 8, 0, 0),
            LinkArea = new LinkArea(0, 0)
        };

        var sourceLinkStart = privacyNotice.Text.LastIndexOf(sourceUrl, StringComparison.Ordinal);
        privacyNotice.LinkArea = new LinkArea(sourceLinkStart, sourceUrl.Length);
        privacyNotice.LinkClicked += (_, _) => Process.Start(new ProcessStartInfo(sourceUrl)
        {
            UseShellExecute = true
        });

        loginLayout.Controls.Add(lblEmail, 0, 0);
        loginLayout.Controls.Add(txtEmail, 1, 0);
        loginLayout.Controls.Add(lblPassword, 0, 1);
        loginLayout.Controls.Add(txtPassword, 1, 1);
        loginLayout.Controls.Add(chkRememberPassword, 1, 2);
        loginLayout.Controls.Add(chkHeadless, 1, 3);
        loginLayout.Controls.Add(btnCheck, 1, 4);
        loginLayout.SetColumnSpan(txtEmail, 2);
        loginLayout.SetColumnSpan(txtPassword, 2);

        calculationLayout.Controls.Add(lblTodayStart, 0, 0);
        calculationLayout.Controls.Add(timeTodayStart, 1, 0);
        calculationLayout.Controls.Add(btnRecalculate, 2, 0);
        calculationLayout.Controls.Add(lblSuggestedEnd, 3, 0);

        mainLayout.Controls.Add(loginLayout, 0, 0);
        mainLayout.Controls.Add(gridShifts, 0, 1);
        mainLayout.Controls.Add(calculationLayout, 0, 2);
        mainLayout.Controls.Add(txtOutput, 0, 3);
        mainLayout.Controls.Add(privacyNotice, 0, 4);
        Controls.Add(mainLayout);

        LoadSettings();

        txtEmail.Text = appSettings.LastEmailAddress;
        chkRememberPassword.Checked = appSettings.RememberPassword;

        if (chkRememberPassword.Checked && !TryLoadSavedCredential())
            chkRememberPassword.Checked = false;

        chkHeadless.Checked = true;
    }

    private async void btnCheck_Click(object? sender, EventArgs e)
    {
        btnCheck.Enabled = false;
        txtOutput.Clear();

        try
        {
            var email = txtEmail.Text.Trim();
            var password = txtPassword.Text;

            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                Log("Enter your email and password first.");
                return;
            }

            appSettings.LastEmailAddress = email;
            appSettings.RememberPassword = chkRememberPassword.Checked;
            SaveSettings();

            if (!chkRememberPassword.Checked)
                DeleteSavedCredential();

            var shifts = await ReadBreatheTimesheetAsync(email, password);

            if (chkRememberPassword.Checked && !SaveCredential(email, password))
                chkRememberPassword.Checked = false;

            currentShifts = shifts;
            PopulateShiftGrid(currentShifts);
            PrefillTodayStartFromWeeklyAverage(currentShifts, DateTime.Today);
            RecalculateFromInputs();
        }
        catch (Exception ex)
        {
            Log("");
            Log("ERROR:");
            Log(ex.ToString());
        }
        finally
        {
            btnCheck.Enabled = true;
        }
    }

    private async Task<List<TimesheetShift>> ReadBreatheTimesheetAsync(string email, string password)
    {
        var shifts = new List<TimesheetShift>();

        Log("Starting Microsoft Edge...");

        using var playwright = await Playwright.CreateAsync();

        await using var browser = await LaunchEdgeAsync(playwright, chkHeadless.Checked);

        var context = await browser.NewContextAsync(new BrowserNewContextOptions
        {
            ViewportSize = new ViewportSize
            {
                Width = 1400,
                Height = 900
            }
        });

        var page = await context.NewPageAsync();

        Log("Opening Breathe login page...");
        await page.GotoAsync(LoginUrl, new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded
        });

        await page.WaitForSelectorAsync("#email-input", new PageWaitForSelectorOptions
        {
            Timeout = 30000
        });

        Log("Entering login details...");

        var emailInput = page.Locator("#email-input");
        var passwordInput = page.Locator("#password-input");

        await emailInput.ClickAsync();
        await emailInput.FillAsync("");
        await emailInput.PressSequentiallyAsync(email, new LocatorPressSequentiallyOptions
        {
            Delay = 30
        });

        await passwordInput.ClickAsync();
        await passwordInput.FillAsync("");
        await passwordInput.PressSequentiallyAsync(password, new LocatorPressSequentiallyOptions
        {
            Delay = 30
        });

        // Wait until React enables the login button.
        var loginButton = page.GetByRole(AriaRole.Button, new PageGetByRoleOptions
        {
            Name = "Login"
        });

        Log("Waiting for Login button to become enabled...");

        await page.WaitForFunctionAsync(
            @"() => {
        const buttons = Array.from(document.querySelectorAll('button'));
        const btn = buttons.find(b => b.innerText.trim() === 'Login');
        return btn && !btn.disabled && !btn.className.includes('cursor-not-allowed');
    }",
            null,
            new PageWaitForFunctionOptions
            {
                Timeout = 15000
            });

        Log("Clicking login...");

        await loginButton.ClickAsync();

        // Give the login request time to complete.
        // Do not immediately go to the timesheet page.
        Log("Waiting for login to complete...");

        try
        {
            await page.WaitForURLAsync(
                url => !url.Contains("/login", StringComparison.OrdinalIgnoreCase),
                new PageWaitForURLOptions
                {
                    Timeout = 30000
                });
        }
        catch
        {
            var currentUrl = page.Url;
            var bodyText = await page.Locator("body").InnerTextAsync();

            Log($"Still on URL: {currentUrl}");
            Log("Page text after login attempt:");
            Log(bodyText.Length > 1500 ? bodyText[..1500] : bodyText);

            throw new Exception("Login did not complete. Check whether Breathe showed an error, MFA prompt, or blocked the automated login.");
        }

        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        Log($"Logged in. Current URL: {page.Url}");

        Log("Opening My Timesheets page...");
        await page.GotoAsync(TimesheetUrl, new PageGotoOptions
        {
            WaitUntil = WaitUntilState.NetworkIdle
        });

        Log("Waiting for timesheet table...");
        await page.WaitForSelectorAsync("[data-testid='elmo-listtable-default']", new PageWaitForSelectorOptions
        {
            Timeout = 30000
        });

        // Ensure "Last 7 days" is selected. Your captured HTML shows this radio option exists
        // and the table rows are displayed underneath it.
        var lastSevenDays = page.GetByText("Last 7 days", new PageGetByTextOptions
        {
            Exact = true
        });

        if (await lastSevenDays.CountAsync() > 0)
        {
            Log("Selecting Last 7 days...");
            await lastSevenDays.ClickAsync();
            await page.WaitForTimeoutAsync(1500);
        }

        var rows = page.Locator("[data-testid^='elmo-listtable-row-default-']");
        var rowCount = await rows.CountAsync();

        Log($"Rows found: {rowCount}");

        for (var i = 0; i < rowCount; i++)
        {
            var row = rows.Nth(i);

            // Each row has multiple .elmo-listtable__data cells.
            // In the uploaded HTML these are:
            // 0 Shift, 1 Status, 2 Lunch break, 3 Break, 4 Hours, 5 Project, 6 Role.
            var cells = await row.Locator(".elmo-listtable__data").AllTextContentsAsync();

            if (cells.Count < 5)
                continue;

            var shiftText = CleanText(cells[0]);
            var statusText = CleanText(cells[1]);
            var lunchText = CleanText(cells[2]);
            var breakText = CleanText(cells[3]);
            var hoursText = CleanText(cells[4]);

            if (!TryParseShiftDate(shiftText, out var shiftDate))
            {
                Log($"Skipped row {i}: could not parse date from '{shiftText}'");
                continue;
            }

            if (!TryParseTimeRange(shiftText, out var startTime, out var endTime))
            {
                Log($"Skipped row {i}: could not parse time range from '{shiftText}'");
                continue;
            }

            if (!TryParseDuration(hoursText, out var duration))
            {
                Log($"Skipped row {i}: could not parse hours from '{hoursText}'");
                continue;
            }

            var usedAssumedHours = false;

            if (IsPending(statusText) && IsSuspiciousDuration(duration, startTime, endTime))
            {
                Log($"WARNING: row {i} is Pending with suspicious hours '{hoursText}' for '{shiftText}'. Assuming 7h 30m.");
                duration = AssumedPendingDay;
                hoursText = "7h 30m assumed";
                usedAssumedHours = true;
            }
            else if (!IsPending(statusText) && IsSuspiciousDuration(duration, startTime, endTime))
            {
                Log($"Skipped row {i}: suspicious non-pending duration '{hoursText}' for '{shiftText}'");
                continue;
            }

            var shift = new TimesheetShift
            {
                Date = shiftDate,
                Start = startTime,
                End = endTime,
                Status = statusText,
                LunchBreakText = lunchText,
                BreakText = breakText,
                HoursText = hoursText,
                Duration = duration,
                UsedAssumedHours = usedAssumedHours
            };

            if (startTime == endTime && duration.TotalMinutes > 0)
            {
                Log($"WARNING: {shiftDate:ddd dd/MM/yyyy} has the same start and end time, but Hours says {hoursText}.");
            }

            if (duration.TotalHours > 12)
            {
                Log($"WARNING: {shiftDate:ddd dd/MM/yyyy} has unusually high hours: {hoursText}.");
            }

            if (duration.TotalMinutes == 0)
            {
                Log($"WARNING: {shiftDate:ddd dd/MM/yyyy} has zero recorded hours.");
            }

            shifts.Add(shift);

            var assumedMarker = shift.UsedAssumedHours ? " | ASSUMED" : "";
            Log($"{shift.Date:ddd dd/MM/yyyy} {shift.Start:hh\\:mm}-{shift.End:hh\\:mm} | {shift.HoursText} | {shift.Status}{assumedMarker}");
        }

        return shifts;
    }

    private string CalculateResult(List<TimesheetShift> allShifts, DateTime today)
    {
        var weekStart = StartOfWeek(today, DayOfWeek.Monday);
        var weekEnd = weekStart.AddDays(4); // Monday to Friday

        var weekShifts = allShifts
            .Where(x => x.Date.Date >= weekStart.Date && x.Date.Date <= weekEnd.Date)
            .OrderBy(x => x.Date)
            .ToList();

        var todaysShiftExists = weekShifts.Any(x => x.Date.Date == today.Date);

        var completedShifts = todaysShiftExists
            ? weekShifts
            : weekShifts.Where(x => x.Date.Date < today.Date).ToList();

        var workedSoFar = TimeSpan.FromMinutes(completedShifts.Sum(x => x.Duration.TotalMinutes));

        var expectedCompletedDays = todaysShiftExists
            ? CountWeekdaysSoFar(today)
            : CountWeekdaysBeforeToday(today);

        var expectedSoFar = TimeSpan.FromMinutes(expectedCompletedDays * 7.5 * 60);

        var normalDay = TimeSpan.FromHours(7.5);
        var surplusBeforeToday = workedSoFar - expectedSoFar;

        var lines = new List<string>
    {
        $"Current working week: {weekStart:dd/MM/yyyy} to {weekEnd:dd/MM/yyyy}",
        $"Today's row found: {(todaysShiftExists ? "Yes" : "No")}",
        "",
        "Shifts counted:"
    };

        foreach (var shift in completedShifts)
        {
            var assumedMarker = shift.UsedAssumedHours ? "  (assumed)" : "";
            lines.Add($"{shift.Date:ddd dd/MM/yyyy}  {shift.Start:hh\\:mm}-{shift.End:hh\\:mm}  {shift.HoursText}  {shift.Status}{assumedMarker}");
        }

        lines.Add("");
        lines.Add($"Worked so far:   {FormatDuration(workedSoFar)}");
        lines.Add($"Expected so far: {FormatDuration(expectedSoFar)}");
        lines.Add("");

        if (completedShifts.Count == 0)
        {
            lines.Add("No completed shifts were found for the current week.");
            return string.Join(Environment.NewLine, lines);
        }

        if (!todaysShiftExists && today.DayOfWeek is >= DayOfWeek.Monday and <= DayOfWeek.Friday)
        {
            var requiredToday = normalDay - surplusBeforeToday;

            lines.Add("Today is not shown in Breathe yet, so this is based on completed previous days.");
            lines.Add("");

            if (surplusBeforeToday.TotalMinutes > 0)
            {
                lines.Add($"You are ahead by {FormatDuration(surplusBeforeToday)} before today.");
                lines.Add($"To hit the weekly target, you only need to work {FormatDuration(requiredToday)} today.");
                lines.Add($"Compared with a normal 7h 30m day, you could leave {FormatDuration(surplusBeforeToday)} early.");
            }
            else if (surplusBeforeToday.TotalMinutes < 0)
            {
                var shortfall = surplusBeforeToday.Duration();

                lines.Add($"You are short by {FormatDuration(shortfall)} before today.");
                lines.Add($"To hit the weekly target, you need to work {FormatDuration(normalDay + shortfall)} today.");
                lines.Add($"Compared with a normal 7h 30m day, you need to stay {FormatDuration(shortfall)} extra.");
            }
            else
            {
                lines.Add("You are exactly on target before today.");
                lines.Add("You need to work a normal 7h 30m today.");
            }

            return string.Join(Environment.NewLine, lines);
        }

        var expectedTotal = TimeSpan.FromMinutes(CountWeekdaysSoFar(today) * 7.5 * 60);
        var difference = workedSoFar - expectedTotal;

        lines.Add($"Expected total: {FormatDuration(expectedTotal)}");
        lines.Add("");

        if (difference.TotalMinutes > 0)
        {
            lines.Add($"You are ahead by {FormatDuration(difference)}.");
            lines.Add($"You could leave {FormatDuration(difference)} early.");
        }
        else if (difference.TotalMinutes < 0)
        {
            lines.Add($"You are short by {FormatDuration(difference.Duration())}.");
            lines.Add($"You need to stay {FormatDuration(difference.Duration())} extra.");
        }
        else
        {
            lines.Add("You are exactly on target.");
        }

        return string.Join(Environment.NewLine, lines);
    }

    private static int CountWeekdaysSoFar(DateTime today)
    {
        var weekStart = StartOfWeek(today, DayOfWeek.Monday);
        var end = today.Date;

        if (end > weekStart.AddDays(4))
            end = weekStart.AddDays(4);

        var count = 0;

        for (var date = weekStart.Date; date <= end.Date; date = date.AddDays(1))
        {
            if (date.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday)
                count++;
        }

        return count;
    }

    private static int CountWeekdaysBeforeToday(DateTime today)
    {
        var weekStart = StartOfWeek(today, DayOfWeek.Monday);
        var end = today.Date.AddDays(-1);

        if (end > weekStart.AddDays(4))
            end = weekStart.AddDays(4);

        var count = 0;

        for (var date = weekStart.Date; date <= end.Date; date = date.AddDays(1))
        {
            if (date.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday)
                count++;
        }

        return count;
    }

    private static DateTime StartOfWeek(DateTime date, DayOfWeek startOfWeek)
    {
        var diff = (7 + (date.DayOfWeek - startOfWeek)) % 7;
        return date.Date.AddDays(-diff);
    }

    private static bool TryParseShiftDate(string shiftText, out DateTime date)
    {
        date = default;

        // Handles:
        // Mon 15 June 202608:33 - 16:39 Notes
        // Mon 15 June 2026 08:33 - 16:39 Notes
        var match = Regex.Match(
            shiftText,
            @"\b(?:Mon|Tue|Wed|Thu|Fri|Sat|Sun)\s+\d{1,2}\s+[A-Za-z]+\s+\d{4}",
            RegexOptions.IgnoreCase);

        if (!match.Success)
            return false;

        var dateText = match.Value.Trim();

        return DateTime.TryParseExact(
            dateText,
            "ddd d MMMM yyyy",
            CultureInfo.GetCultureInfo("en-GB"),
            DateTimeStyles.None,
            out date);
    }

    private static bool TryParseTimeRange(string shiftText, out TimeSpan start, out TimeSpan end)
    {
        start = default;
        end = default;

        // Handles:
        // Mon 15 June 202608:33 - 16:39 Notes
        // Mon 15 June 2026 08:33 - 16:39 Notes
        var match = Regex.Match(
            shiftText,
            @"\d{4}\s*(?<start>\d{1,2}:\d{2})\s*(?:-|–|to)\s*(?<end>\d{1,2}:\d{2})",
            RegexOptions.IgnoreCase);

        if (!match.Success)
        {
            // Fallback: just find any time range in the text.
            match = Regex.Match(
                shiftText,
                @"(?<start>\b\d{1,2}:\d{2}\b)\s*(?:-|–|to)\s*(?<end>\b\d{1,2}:\d{2}\b)",
                RegexOptions.IgnoreCase);
        }

        if (!match.Success)
            return false;

        return TimeSpan.TryParse(match.Groups["start"].Value, CultureInfo.InvariantCulture, out start)
            && TimeSpan.TryParse(match.Groups["end"].Value, CultureInfo.InvariantCulture, out end);
    }

    private static bool TryParseDuration(string text, out TimeSpan duration)
    {
        duration = TimeSpan.Zero;

        text = CleanText(text);

        // Handles:
        // 7h 25m
        // 7h
        // 25m
        var match = Regex.Match(
            text,
            @"^(?:(?<h>\d+)\s*h)?\s*(?:(?<m>\d+)\s*m)?$",
            RegexOptions.IgnoreCase);

        if (!match.Success)
            return false;

        var hours = 0;
        var minutes = 0;

        if (match.Groups["h"].Success)
            hours = int.Parse(match.Groups["h"].Value);

        if (match.Groups["m"].Success)
            minutes = int.Parse(match.Groups["m"].Value);

        if (hours == 0 && minutes == 0 && !text.Contains("0"))
            return false;

        duration = TimeSpan.FromMinutes((hours * 60) + minutes);
        return true;
    }

    private static string FormatDuration(TimeSpan value)
    {
        var totalMinutes = (int)Math.Round(value.TotalMinutes);
        var hours = totalMinutes / 60;
        var minutes = Math.Abs(totalMinutes % 60);

        if (hours == 0)
            return $"{minutes}m";

        return $"{hours}h {minutes}m";
    }

    private static string CleanText(string value)
    {
        return Regex.Replace(value ?? "", @"\s+", " ").Trim();
    }

    private void Log(string message)
    {
        if (InvokeRequired)
        {
            Invoke(() => Log(message));
            return;
        }

        txtOutput.AppendText(message + Environment.NewLine);
    }

    private static bool IsPending(string statusText)
    {
        return statusText.Contains("Pending", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsSuspiciousDuration(TimeSpan duration, TimeSpan startTime, TimeSpan endTime)
    {
        if (duration.TotalHours > 12)
            return true;

        if (duration.TotalMinutes == 0)
            return true;

        if (startTime == endTime)
            return true;

        return false;
    }

    private void LoadSettings()
    {
        try
        {
            if (!File.Exists(settingsPath))
            {
                appSettings = new AppSettings
                {
                    LastEmailAddress = ""
                };

                return;
            }

            var json = File.ReadAllText(settingsPath);

            appSettings = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings
            {
                LastEmailAddress = ""
            };
        }
        catch
        {
            appSettings = new AppSettings
            {
                LastEmailAddress = ""
            };
        }
    }

    private void SaveSettings()
    {
        try
        {
            var folder = Path.GetDirectoryName(settingsPath);

            if (!string.IsNullOrWhiteSpace(folder))
                Directory.CreateDirectory(folder);

            var json = JsonSerializer.Serialize(appSettings, new JsonSerializerOptions
            {
                WriteIndented = true
            });

            File.WriteAllText(settingsPath, json);
        }
        catch
        {
            // Ignore settings save failures. The app can still run.
        }
    }

    private void PopulateShiftGrid(List<TimesheetShift> shifts)
    {
        isPopulatingShiftGrid = true;

        try
        {
            gridShifts.Rows.Clear();

            var weekStart = StartOfWeek(DateTime.Today, DayOfWeek.Monday);
            var weekEnd = weekStart.AddDays(4);
            var weekShifts = shifts
                .Where(x => x.Date.Date >= weekStart && x.Date.Date <= weekEnd)
                .OrderBy(x => x.Date)
                .ToList();

            for (var date = weekStart; date <= weekEnd; date = date.AddDays(1))
            {
                var dayShifts = weekShifts
                    .Where(x => x.Date.Date == date.Date)
                    .ToList();

                if (dayShifts.Count == 0)
                {
                    var isToday = date.Date == DateTime.Today;
                    var rowIndex = gridShifts.Rows.Add(
                        date.ToString("ddd dd/MM/yyyy"),
                        isToday ? timeTodayStart.Value.ToString("HH:mm") : "",
                        "",
                        isToday ? "Today's calculated finish" : "Missing from Breathe",
                        isToday ? CreditTodayEstimate : CreditNotCounted,
                        "");
                    var row = gridShifts.Rows[rowIndex];
                    row.Cells["Start"].ReadOnly = true;
                    row.Cells["End"].ReadOnly = true;
                    row.Cells["CreditedHours"].ReadOnly = true;
                    row.DefaultCellStyle.BackColor = isToday ? Color.AliceBlue : Color.LemonChiffon;

                    if (isToday)
                        SetFixedCreditModeCell(row, CreditTodayEstimate);

                    continue;
                }

                foreach (var shift in dayShifts)
                {
                    var rowIndex = gridShifts.Rows.Add(
                        shift.Date.ToString("ddd dd/MM/yyyy"),
                        shift.Start.ToString(@"hh\:mm"),
                        shift.End.ToString(@"hh\:mm"),
                        shift.Status,
                        CreditRecorded,
                        FormatDuration(shift.Duration));
                    var row = gridShifts.Rows[rowIndex];
                    SetFixedCreditModeCell(row, CreditRecorded);
                    row.Cells["CreditedHours"].ReadOnly = true;

                    if (shift.Date.Date == DateTime.Today)
                    {
                        row.Cells["Start"].ReadOnly = true;
                        row.Cells["End"].ReadOnly = true;
                        SetFixedCreditModeCell(row, CreditTodayEstimate);
                        row.Cells["Status"].Value = "Today's calculated finish";
                        row.DefaultCellStyle.BackColor = Color.AliceBlue;
                    }
                }
            }
        }
        finally
        {
            isPopulatingShiftGrid = false;
        }
    }

    private void SetFixedCreditModeCell(DataGridViewRow row, string value)
    {
        var columnIndex = gridShifts.Columns["CreditMode"]?.Index ??
            throw new InvalidOperationException("The credit mode column has not been created.");
        row.Cells[columnIndex] = new DataGridViewTextBoxCell
        {
            Value = value
        };
        row.Cells[columnIndex].ReadOnly = true;
    }

    private void UpdateMissingDayCreditControls(DataGridViewRow row)
    {
        var creditMode = row.Cells["CreditMode"].Value?.ToString() ?? CreditNotCounted;
        var hoursCell = row.Cells["CreditedHours"];

        switch (creditMode)
        {
            case CreditNormalDay:
                hoursCell.Value = FormatDuration(AssumedPendingDay);
                hoursCell.ReadOnly = true;
                break;

            case CreditCustom:
                if (string.IsNullOrWhiteSpace(hoursCell.Value?.ToString()))
                    hoursCell.Value = FormatDuration(AssumedPendingDay);

                hoursCell.ReadOnly = false;
                break;

            default:
                hoursCell.Value = "";
                hoursCell.ReadOnly = true;
                hoursCell.ErrorText = "";
                break;
        }
    }

    private static async Task<IBrowser> LaunchEdgeAsync(IPlaywright playwright, bool headless)
    {
        try
        {
            return await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
            {
                Channel = "msedge",
                Headless = headless,
                SlowMo = headless ? 0 : 100
            });
        }
        catch (PlaywrightException ex)
        {
            throw new InvalidOperationException(
                "Microsoft Edge could not be started. Make sure the current stable version of Edge " +
                "is installed and that your workplace browser policy allows automated browser control.",
                ex);
        }
    }

    private bool TryLoadSavedCredential()
    {
        try
        {
            using var credential = new Credential
            {
                Target = CredentialTarget,
                Type = CredentialType.Generic
            };

            if (!credential.Load() || string.IsNullOrWhiteSpace(credential.Password))
                return false;

            if (!string.IsNullOrWhiteSpace(credential.Username))
                txtEmail.Text = credential.Username;

            txtPassword.Text = credential.Password;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private bool SaveCredential(string email, string password)
    {
        try
        {
            using var credential = new Credential(email, password, CredentialTarget, CredentialType.Generic)
            {
                PersistanceType = PersistanceType.LocalComputer
            };

            if (!credential.Save())
            {
                Log("WARNING: Windows Credential Manager could not save the password.");

                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            Log($"WARNING: The password could not be saved securely: {ex.Message}");
            return false;
        }
    }

    private static void DeleteSavedCredential()
    {
        try
        {
            using var credential = new Credential
            {
                Target = CredentialTarget,
                Type = CredentialType.Generic
            };

            if (credential.Exists())
                credential.Delete();
        }
        catch
        {
            // A missing or inaccessible credential should not prevent the app running.
        }
    }

    private void PrefillTodayStartFromWeeklyAverage(List<TimesheetShift> shifts, DateTime today)
    {
        var weekStart = StartOfWeek(today, DayOfWeek.Monday);
        var completedStarts = shifts
            .Where(x => x.Date.Date >= weekStart.Date && x.Date.Date < today.Date)
            .Select(x => x.Start.TotalMinutes)
            .ToList();

        if (completedStarts.Count == 0)
            return;

        var averageStartMinutes = (int)Math.Round(completedStarts.Average(), MidpointRounding.AwayFromZero);
        timeTodayStart.Value = today.Date.AddMinutes(averageStartMinutes);
    }

    private void RecalculateFromInputs()
    {
        txtOutput.Clear();

        var weekStart = StartOfWeek(DateTime.Today, DayOfWeek.Monday);
        var today = DateTime.Today;

        var workedMinutes = 0;
        var creditedMissingDays = new List<string>();
        var invalidCustomDays = new List<string>();

        foreach (DataGridViewRow row in gridShifts.Rows)
        {
            var dateText = row.Cells["Date"].Value?.ToString() ?? "";

            if (!DateTime.TryParse(dateText, out var date))
                continue;

            if (date.Date >= today.Date)
                continue;

            var creditMode = row.Cells["CreditMode"].Value?.ToString() ?? CreditRecorded;

            if (creditMode == CreditNormalDay)
            {
                workedMinutes += (int)AssumedPendingDay.TotalMinutes;
                creditedMissingDays.Add($"{date:ddd dd/MM}: {FormatDuration(AssumedPendingDay)} (normal day)");
                continue;
            }

            if (creditMode == CreditCustom)
            {
                var customHoursText = row.Cells["CreditedHours"].Value?.ToString() ?? "";

                if (!TryParseCreditedHours(customHoursText, out var customMinutes))
                {
                    row.Cells["CreditedHours"].ErrorText = "Enter hours as 7:30, 7h 30m, or 7.5.";
                    invalidCustomDays.Add(date.ToString("ddd dd/MM"));
                    continue;
                }

                row.Cells["CreditedHours"].ErrorText = "";
                workedMinutes += customMinutes;
                creditedMissingDays.Add($"{date:ddd dd/MM}: {FormatDuration(TimeSpan.FromMinutes(customMinutes))} (custom)");
                continue;
            }

            if (creditMode == CreditNotCounted)
                continue;

            var startText = row.Cells["Start"].Value?.ToString() ?? "";
            var endText = row.Cells["End"].Value?.ToString() ?? "";

            if (!TimeSpan.TryParse(startText, out var start))
                continue;

            if (!TimeSpan.TryParse(endText, out var end))
                continue;

            var duration = end - start;

            if (duration < TimeSpan.Zero)
                duration += TimeSpan.FromDays(1);

            // Assumes a lunch break for each completed day.
            duration -= LunchBreak;

            workedMinutes += (int)duration.TotalMinutes;
        }

        var targetWeekMinutes = (int)(7.5 * 60 * 5);
        var remainingMinutes = targetWeekMinutes - workedMinutes;

        Log("----- RESULT -----");
        Log($"Current working week: {weekStart:dd/MM/yyyy} to {weekStart.AddDays(4):dd/MM/yyyy}");
        Log("");
        Log($"Worked before today: {FormatDuration(TimeSpan.FromMinutes(workedMinutes))}");
        Log($"Weekly target:       {FormatDuration(TimeSpan.FromMinutes(targetWeekMinutes))}");
        Log($"Remaining today:     {FormatDuration(TimeSpan.FromMinutes(Math.Max(0, remainingMinutes)))}");

        if (creditedMissingDays.Count > 0)
        {
            Log("");
            Log("Credited missing days:");
            foreach (var creditedDay in creditedMissingDays)
                Log($"  {creditedDay}");
        }

        if (invalidCustomDays.Count > 0)
        {
            Log("");
            Log($"WARNING: Enter valid custom hours for {string.Join(", ", invalidCustomDays)}.");
        }

        Log("");

        var todayStart = timeTodayStart.Value.TimeOfDay;

        // remainingMinutes is working time. Include today's unpaid lunch when
        // converting it to a clock time, otherwise Friday's finish is 30
        // minutes too early.
        var finish = todayStart.Add(TimeSpan.FromMinutes(remainingMinutes)).Add(LunchBreak);

        UpdateTodayProjectionRow(today, todayStart, finish, remainingMinutes);
        lblSuggestedEnd.Text = $"Suggested finish: {finish:hh\\:mm}";

        Log($"Today's start:       {todayStart:hh\\:mm}");
        Log($"Suggested finish:    {finish:hh\\:mm}");

        var normalFinish = todayStart.Add(TimeSpan.FromHours(7.5)).Add(LunchBreak);

        if (finish < normalFinish)
        {
            Log($"You can leave {FormatDuration(normalFinish - finish)} early compared with a normal day.");
        }
        else if (finish > normalFinish)
        {
            Log($"You need to stay {FormatDuration(finish - normalFinish)} extra compared with a normal day.");
        }
        else
        {
            Log("You need to work a normal 7h 30m day.");
        }
    }

    private void UpdateTodayProjectionRow(
        DateTime today,
        TimeSpan start,
        TimeSpan finish,
        int requiredWorkingMinutes)
    {
        var wasPopulating = isPopulatingShiftGrid;
        isPopulatingShiftGrid = true;

        try
        {
            foreach (DataGridViewRow row in gridShifts.Rows)
            {
                var dateText = row.Cells["Date"].Value?.ToString() ?? "";
                if (!DateTime.TryParse(dateText, out var rowDate) || rowDate.Date != today.Date)
                    continue;

                row.Cells["Start"].Value = start.ToString(@"hh\:mm");
                row.Cells["End"].Value = finish.ToString(@"hh\:mm");
                row.Cells["Status"].Value = "Today's calculated finish";
                SetFixedCreditModeCell(row, CreditTodayEstimate);
                row.Cells["CreditedHours"].Value = FormatDuration(
                    TimeSpan.FromMinutes(Math.Max(0, requiredWorkingMinutes)));
                row.Cells["Start"].ReadOnly = true;
                row.Cells["End"].ReadOnly = true;
                row.Cells["CreditedHours"].ReadOnly = true;
                row.DefaultCellStyle.BackColor = Color.AliceBlue;
                break;
            }
        }
        finally
        {
            isPopulatingShiftGrid = wasPopulating;
        }
    }

    private static bool TryParseCreditedHours(string text, out int minutes)
    {
        minutes = 0;
        text = CleanText(text);

        var clockMatch = Regex.Match(text, @"^(?<hours>\d{1,2}):(?<minutes>[0-5]\d)$");
        if (clockMatch.Success)
        {
            minutes = (int.Parse(clockMatch.Groups["hours"].Value) * 60) +
                int.Parse(clockMatch.Groups["minutes"].Value);
            return minutes <= 24 * 60;
        }

        if (TryParseDuration(text, out var duration) && duration.TotalMinutes <= 24 * 60)
        {
            minutes = (int)Math.Round(duration.TotalMinutes);
            return true;
        }

        if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out var decimalHours) ||
            decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out decimalHours))
        {
            if (decimalHours is >= 0 and <= 24)
            {
                minutes = (int)Math.Round(decimalHours * 60, MidpointRounding.AwayFromZero);
                return true;
            }
        }

        return false;
    }

    private sealed class TimesheetShift
    {
        public DateTime Date { get; set; }
        public TimeSpan Start { get; set; }
        public TimeSpan End { get; set; }
        public string Status { get; set; } = "";
        public string LunchBreakText { get; set; } = "";
        public string BreakText { get; set; } = "";
        public string HoursText { get; set; } = "";
        public TimeSpan Duration { get; set; }
        public bool UsedAssumedHours { get; set; }
    }

    private sealed class AppSettings
    {
        public string LastEmailAddress { get; set; } = "";
        public bool RememberPassword { get; set; }
    }
}
