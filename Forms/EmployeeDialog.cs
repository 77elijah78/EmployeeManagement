using EmployeeManagement.Helpers;
using EmployeeManagement.Models;
using EmployeeManagement.Services;

namespace EmployeeManagement.Forms;

public class EmployeeDialog : Form
{
    private readonly Employee? existing;
    private ModernInput txtFirst = null!, txtLast = null!, txtFather = null!, txtNatCode = null!,
                    txtPassport = null!, txtAddress = null!, txtPhone = null!, txtPosition = null!,
                    txtBankAccount = null!, txtCompanyCode = null!, txtEducation = null!,
                    txtAcademicDegree = null!, txtMilitaryExemption = null!;
    private ModernInput dtpHire = null!, dtpBirth = null!, dtpExit = null!, dtpMilitaryEnd = null!;
    private ComboBox cmbDept = null!, cmbMilitaryStatus = null!;
    private CheckBox chkActive = null!, chkHasExit = null!;
    private Label lblError = null!;

    /// <summary>
    /// True when this dialog edits a staged import-correction row instead of a database
    /// employee: saving then only returns the corrected data (<see cref="CorrectionResult"/>)
    /// and never writes to the database — the correction page decides when to import.
    /// </summary>
    private readonly bool importCorrectionMode;

    /// <summary>The corrected employee, set when an import-correction edit is confirmed.</summary>
    public Employee? CorrectionResult { get; private set; }

    public EmployeeDialog(Employee? emp)
    {
        existing = emp;
        InitializeComponent();
        if (existing != null) PopulateFields();
    }

    /// <summary>Opens the same form for a staged import row, on a private copy of its data.</summary>
    public EmployeeDialog(Employee stagedEmployee, bool importCorrection)
    {
        importCorrectionMode = importCorrection;
        existing = importCorrection ? CloneEmployee(stagedEmployee) : stagedEmployee;
        InitializeComponent();
        PopulateFields();
    }

    private static Employee CloneEmployee(Employee e) => new()
    {
        Id = e.Id, EmployeeNumber = e.EmployeeNumber, FirstName = e.FirstName, LastName = e.LastName,
        FatherName = e.FatherName, NationalCode = e.NationalCode, PassportNumber = e.PassportNumber,
        BirthDate = e.BirthDate, Address = e.Address, Phone = e.Phone, Email = e.Email,
        Department = e.Department, Position = e.Position, BankAccount = e.BankAccount,
        CompanyCode = e.CompanyCode, HireDate = e.HireDate, ExitDate = e.ExitDate,
        Education = e.Education, AcademicDegree = e.AcademicDegree,
        MilitaryServiceStatus = e.MilitaryServiceStatus, MilitaryExemptionType = e.MilitaryExemptionType,
        MilitaryServiceEndDate = e.MilitaryServiceEndDate, IsActive = e.IsActive,
        IsDeleted = e.IsDeleted, DeletedAt = e.DeletedAt, AvatarColor = e.AvatarColor,
    };

    private void InitializeComponent()
    {
        Text = existing == null ? S.AddEmployee : S.EditEmployee;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
        BackColor = ThemeManager.BackDark; ForeColor = ThemeManager.TextPrimary; AutoScroll = true;

        const int fieldW = 250;
        var f = new Stack(this, FormKit.CardPad, FormKit.CardPad);
        var cols = FormKit.Columns(2, fieldW, FormKit.CardPad, FormKit.ColGap);
        int cw = FormKit.ColumnsWidth(2, fieldW);

        f.Title(existing == null ? S.AddNewEmployee : S.EditEmployee);
        f.Line(existing != null
            ? S.LabelValue(S.EmpNumber, existing.EmployeeNumber) + "  ·  " + S.LabelValue(S.HireDate, ShamsiDate.ToShamsi(existing.HireDate))
            : S.EmpNumberAuto,
            ThemeManager.Small, existing != null ? ThemeManager.Accent : ThemeManager.TextMuted);

        // ── IDENTITY ──
        f.Section(S.SectionIdentity, cw);

        f.BeginFieldRow();
        txtFirst = f.RowField(S.FirstName, UIFactory.ModernTextBox(0, 0, fieldW), fieldW, cols[0], required: true);
        txtLast = f.RowField(S.LastName, UIFactory.ModernTextBox(0, 0, fieldW), fieldW, cols[1], required: true);
        f.EndFieldRow();

        f.BeginFieldRow();
        txtFather = f.RowField(S.FatherName, UIFactory.ModernTextBox(0, 0, fieldW), fieldW, cols[0]);
        txtNatCode = f.RowField(S.NationalCode, UIFactory.ModernTextBox(0, 0, fieldW, rtl: false), fieldW, cols[1], required: true);
        f.EndFieldRow();
        txtNatCode.MaxLength = 10;
        txtNatCode.PlaceholderText = S.PlaceholderNC;

        f.BeginFieldRow();
        dtpBirth = f.RowField(S.BirthDate, UIFactory.ShamsiDateBox(0, 0, fieldW, new DateTime(1990, 1, 1)), fieldW, cols[0]);
        txtPassport = f.RowField(S.Passport, UIFactory.ModernTextBox(0, 0, fieldW, rtl: false), fieldW, cols[1]);
        f.EndFieldRow();
        txtPassport.MaxLength = 30;

        // ── CONTACT ──
        f.Section(S.SectionContact, cw);

        f.BeginFieldRow();
        txtPhone = f.RowField(S.Phone, UIFactory.ModernTextBox(0, 0, fieldW, rtl: false), fieldW, cols[0]);
        txtBankAccount = f.RowField(S.BankAccount, UIFactory.ModernTextBox(0, 0, fieldW, rtl: false), fieldW, cols[1]);
        f.EndFieldRow();
        txtPhone.MaxLength = 20;
        txtPhone.PlaceholderText = S.PlaceholderPhone;
        txtBankAccount.MaxLength = 24;
        txtBankAccount.PlaceholderText = S.PlaceholderBank;

        txtAddress = f.Field(S.Address, UIFactory.ModernTextBox(0, 0, cw), cw);
        txtAddress.PlaceholderText = S.PlaceholderAddress;

        // ── EMPLOYMENT ──
        f.Section(S.SectionEmployment, cw);

        f.BeginFieldRow();
        cmbDept = f.RowField(S.Department, UIFactory.ModernCombo(0, 0, fieldW), fieldW, cols[0], required: true);
        txtPosition = f.RowField(S.Position, UIFactory.ModernTextBox(0, 0, fieldW), fieldW, cols[1]);
        f.EndFieldRow();
        try { foreach (var d in EmployeeService.GetDepartments()) cmbDept.Items.Add(d.Name); } catch { }
        if (cmbDept.Items.Count > 0) cmbDept.SelectedIndex = 0;

        f.BeginFieldRow();
        txtCompanyCode = f.RowField(S.CompanyCode, UIFactory.ModernTextBox(0, 0, fieldW), fieldW, cols[0], required: importCorrectionMode);
        dtpHire = f.RowField(S.HireDate, UIFactory.OptionalShamsiDateBox(0, 0, fieldW), fieldW, cols[1]);
        f.EndFieldRow();

        chkActive = Check(S.Active, true);
        chkHasExit = Check(S.WithColon(S.ExitDate), false);
        chkHasExit.CheckedChanged += (s, e) => dtpExit.Enabled = chkHasExit.Checked;

        dtpExit = UIFactory.OptionalShamsiDateBox(0, 0, 160);
        dtpExit.Enabled = false;

        var exitRow = new FormKit.Row(this, FormKit.CardPad, f.Y, FormKit.InputH);
        exitRow.Add(chkActive);
        exitRow.Space(FormKit.ItemGap + 8);
        exitRow.Add(chkHasExit);
        exitRow.Space(FormKit.ItemGap);
        exitRow.Add(dtpExit, 160);
        f.Gap(FormKit.InputH + FormKit.RowGap);

        // ── EDUCATION ──
        f.Section(S.SectionEducation, cw);
        f.BeginFieldRow();
        txtEducation = f.RowField(S.Education, UIFactory.ModernTextBox(0, 0, fieldW), fieldW, cols[0]);
        txtAcademicDegree = f.RowField(S.AcademicDegree, UIFactory.ModernTextBox(0, 0, fieldW), fieldW, cols[1]);
        f.EndFieldRow();

        // ── MILITARY SERVICE (optional) ──
        f.Section(S.SectionMilitary, cw);
        f.BeginFieldRow();
        cmbMilitaryStatus = f.RowField(S.MilitaryStatus, UIFactory.ModernCombo(0, 0, fieldW), fieldW, cols[0]);
        cmbMilitaryStatus.Items.AddRange(["", S.MilitaryCompleted, S.MilitaryExempt, S.MilitaryServing, S.MilitaryNotApplicable]);
        cmbMilitaryStatus.SelectedIndex = 0;
        txtMilitaryExemption = f.RowField(S.MilitaryExemptionType, UIFactory.ModernTextBox(0, 0, fieldW), fieldW, cols[1]);
        f.EndFieldRow();
        dtpMilitaryEnd = f.Field(S.MilitaryServiceEndDate, UIFactory.OptionalShamsiDateBox(0, 0, fieldW), fieldW);

        // Live validation: each field is checked as the user types (red frame + message
        // under the field), instead of only when Save is pressed. The Save handler below
        // keeps the same checks as the final gate before anything is written.
        LiveValidation.Attach(txtFirst, () =>
            string.IsNullOrWhiteSpace(txtFirst.Text) ? S.FirstNameRequired : null);
        LiveValidation.Attach(txtLast, () =>
            string.IsNullOrWhiteSpace(txtLast.Text) ? S.LastNameRequired : null);
        LiveValidation.Attach(txtNatCode, ValidateNationalCodeLive);
        LiveValidation.Attach(txtPhone, () =>
            ImportValidationService.IsValidPhone(txtPhone.Text) ? null : S.PhoneInvalid);
        LiveValidation.Attach(txtBankAccount, () =>
            ImportValidationService.IsValidBankAccount(txtBankAccount.Text) ? null : S.BankAccount24Digits);
        LiveValidation.Attach(txtCompanyCode, () =>
        {
            string cc = PersianDigits.ToLatin(txtCompanyCode.Text.Trim());
            if (importCorrectionMode && cc.Length == 0) return S.CompanyCodeRequired;
            return cc.Length > 0 && !ImportValidationService.IsValidCompanyCode(cc) ? S.CompanyCodeNumeric : null;
        });

        lblError = new ModernTextLabel
        {
            Font = ThemeManager.Small, ForeColor = ThemeManager.Danger, BackColor = Color.Transparent,
            MaximumSize = new Size(cw, TextLayout.LineHeight(ThemeManager.Small) * 4 + 6),
        };
        FormKit.Right(this, lblError, FormKit.CardPad, f.Y);
        f.Gap(FormKit.SectionGap);

        var btnSave = UIFactory.AccentButton(importCorrectionMode ? S.Confirm : existing == null ? S.AddEmployee : S.Save, 0, 0, 180, FormKit.ControlH);
        btnSave.Click += BtnSave_Click;
        var btnCancel = UIFactory.GhostButton(S.Cancel, 0, 0, 120, FormKit.ControlH);
        btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
        var btnRow = new FormKit.Row(this, FormKit.CardPad, f.Y, FormKit.ControlH);
        btnRow.Add(btnSave);
        btnRow.Add(btnCancel);
        f.Gap(FormKit.ControlH);

        // Size the dialog to the flow it just built. Doing this after the fact is what left the
        // dialog over 1000px tall — taller than most screens — with its Save button below the
        // fold. Capped to the working area so a long form scrolls instead of running off.
        int designH = f.Y + FormKit.CardPad;
        int designW = FormKit.ColumnsWidth(2, fieldW) + FormKit.CardPad * 2;
        ClientSize = new Size(designW, designH);
        ResponsiveDialog.Fit(this, designW, designH);
    }

    private static CheckBox Check(string text, bool value) => new()
    {
        Text = text, Checked = value, AutoSize = true, RightToLeft = RightToLeft.Yes,
        ForeColor = ThemeManager.TextSecondary, Font = ThemeManager.Body, BackColor = Color.Transparent,
    };

    private void PopulateFields()
    {
        if (existing == null) return;
        txtFirst.Text = existing.FirstName; txtLast.Text = existing.LastName;
        txtFather.Text = existing.FatherName; txtNatCode.Text = existing.NationalCode;
        txtPassport.Text = existing.PassportNumber;
        dtpBirth.Text = ShamsiDate.ToShamsi(existing.BirthDate); dtpBirth.Tag = existing.BirthDate;
        txtPhone.Text = existing.Phone; txtAddress.Text = existing.Address;
        txtBankAccount.Text = existing.BankAccount; txtCompanyCode.Text = existing.CompanyCode;
        txtPosition.Text = existing.Position;
        if (existing.HireDate.HasValue)
        {
            dtpHire.Text = ShamsiDate.ToShamsi(existing.HireDate.Value);
            dtpHire.Tag = existing.HireDate.Value;
        }
        txtEducation.Text = existing.Education;
        txtAcademicDegree.Text = existing.AcademicDegree;
        txtMilitaryExemption.Text = existing.MilitaryExemptionType;
        if (existing.MilitaryServiceEndDate.HasValue)
        {
            dtpMilitaryEnd.Text = ShamsiDate.ToShamsi(existing.MilitaryServiceEndDate.Value);
            dtpMilitaryEnd.Tag = existing.MilitaryServiceEndDate.Value;
        }
        for (int i = 0; i < cmbMilitaryStatus.Items.Count; i++)
            if (cmbMilitaryStatus.Items[i]?.ToString() == existing.MilitaryServiceStatus) { cmbMilitaryStatus.SelectedIndex = i; break; }
        chkActive.Checked = existing.IsActive;
        if (existing.ExitDate.HasValue)
        {
            chkHasExit.Checked = true;
            dtpExit.Text = ShamsiDate.ToShamsi(existing.ExitDate.Value);
            dtpExit.Tag = existing.ExitDate.Value;
        }
        bool deptFound = false;
        for (int i = 0; i < cmbDept.Items.Count; i++)
            if (cmbDept.Items[i]?.ToString() == existing.Department) { cmbDept.SelectedIndex = i; deptFound = true; break; }
        // A staged row's department is its source sheet, which may not exist as a
        // department yet (it is created when the corrected row is imported). Keep the
        // name visible/selectable instead of silently swapping in the first department.
        if (!deptFound && importCorrectionMode && !string.IsNullOrWhiteSpace(existing.Department))
        {
            cmbDept.Items.Add(existing.Department);
            cmbDept.SelectedItem = existing.Department;
        }
    }

    // Cache for the live duplicate lookup: typing the same 10 digits again must not
    // hit the database on every keystroke.
    private string? _lastLiveNc;
    private string? _lastLiveNcError;

    private string? ValidateNationalCodeLive()
    {
        string nc = ImportValidationService.NormalizeNationalCode(txtNatCode.Text);
        if (nc.Length == 0) return S.NCRequired;
        if (!ImportValidationService.IsValidNationalCode(nc)) return S.NC10Digits;
        if (string.Equals(nc, _lastLiveNc, StringComparison.Ordinal)) return _lastLiveNcError;
        _lastLiveNc = nc;
        _lastLiveNcError = null;
        try
        {
            var dup = EmployeeService.FindByNationalCode(nc);
            if (dup != null && (existing == null || dup.Id != existing.Id))
                _lastLiveNcError = S.LabelValue(S.DuplicateInSystem, dup.FullName);
        }
        catch { /* no permission / no DB yet: the Save gate reports it */ }
        return _lastLiveNcError;
    }

    private void BtnSave_Click(object? sender, EventArgs e)
    {
        lblError.Text = "";
        if (string.IsNullOrWhiteSpace(txtFirst.Text)) { lblError.Text = S.FirstNameRequired; LiveValidation.SetError(txtFirst, S.FirstNameRequired); txtFirst.Focus(); return; }
        if (string.IsNullOrWhiteSpace(txtLast.Text)) { lblError.Text = S.LastNameRequired; LiveValidation.SetError(txtLast, S.LastNameRequired); txtLast.Focus(); return; }
        if (cmbDept.SelectedItem == null) { lblError.Text = S.SelectDepartment; return; }
        var nc = ImportValidationService.NormalizeNationalCode(txtNatCode.Text);
        if (nc.Length == 0) { lblError.Text = S.NCRequired; LiveValidation.SetError(txtNatCode, S.NCRequired); txtNatCode.Focus(); return; }
        if (!ImportValidationService.IsValidNationalCode(nc)) { lblError.Text = S.NC10Digits; LiveValidation.SetError(txtNatCode, S.NC10Digits); txtNatCode.Focus(); return; }
        // Same rule as the Excel import: a national code already in the system is a
        // duplicate, whatever the name or phone say. This must run when EDITING too —
        // previously it only ran on create, so changing an employee's national code to
        // another employee's code saved without any error. The employee being edited is
        // excluded (keeping your own code is not a duplicate). In import-correction mode
        // the staged row has no database identity yet, so any system match is a duplicate.
        var dup = EmployeeService.FindByNationalCode(nc);
        if (dup != null && (existing == null || dup.Id != existing.Id))
        { lblError.Text = S.LabelValue(S.DuplicateInSystem, dup.FullName); LiveValidation.SetError(txtNatCode, lblError.Text); txtNatCode.Focus(); return; }
        string companyCode = PersianDigits.ToLatin(txtCompanyCode.Text.Trim());
        if (importCorrectionMode && companyCode.Length == 0)
        { lblError.Text = S.CompanyCodeRequired; LiveValidation.SetError(txtCompanyCode, S.CompanyCodeRequired); txtCompanyCode.Focus(); return; }
        if (companyCode.Length > 0 && !ImportValidationService.IsValidCompanyCode(companyCode))
        { lblError.Text = S.CompanyCodeNumeric; LiveValidation.SetError(txtCompanyCode, S.CompanyCodeNumeric); txtCompanyCode.Focus(); return; }
        if (!ImportValidationService.IsValidPhone(txtPhone.Text))
        { lblError.Text = S.PhoneInvalid; LiveValidation.SetError(txtPhone, S.PhoneInvalid); txtPhone.Focus(); return; }
        if (!ImportValidationService.IsValidBankAccount(txtBankAccount.Text))
        { lblError.Text = S.BankAccount24Digits; LiveValidation.SetError(txtBankAccount, S.BankAccount24Digits); txtBankAccount.Focus(); return; }

        if (!UIFactory.TryGetShamsiDate(dtpBirth, out DateTime birthDate))
        { lblError.Text = S.EnterDate; dtpBirth.Focus(); return; }
        if (birthDate > DateTime.Today)
        { lblError.Text = S.BirthInPast; dtpBirth.Focus(); return; }
        if (!UIFactory.TryGetOptionalShamsiDate(dtpHire, out DateTime? hireDate))
        { lblError.Text = S.EnterDate; dtpHire.Focus(); return; }
        DateTime? exitDate = null;
        if (chkHasExit.Checked && !UIFactory.TryGetOptionalShamsiDate(dtpExit, out exitDate))
        { lblError.Text = S.EnterDate; dtpExit.Focus(); return; }
        if (chkHasExit.Checked && !exitDate.HasValue) { lblError.Text = S.EnterDate; dtpExit.Focus(); return; }
        if (exitDate.HasValue && hireDate.HasValue && exitDate.Value < hireDate.Value) { lblError.Text = S.ExitAfterHire; dtpExit.Focus(); return; }
        if (!UIFactory.TryGetOptionalShamsiDate(dtpMilitaryEnd, out DateTime? militaryEnd))
        { lblError.Text = S.EnterDate; dtpMilitaryEnd.Focus(); return; }

        var emp = existing ?? new Employee();
        emp.FirstName = txtFirst.Text.Trim(); emp.LastName = txtLast.Text.Trim();
        emp.FatherName = txtFather.Text.Trim(); emp.NationalCode = nc;
        emp.PassportNumber = txtPassport.Text.Trim(); emp.BirthDate = birthDate;
        emp.Address = txtAddress.Text.Trim(); emp.Phone = txtPhone.Text.Trim();
        // Email has no field in this dialog: leave the existing value untouched instead
        // of wiping it on every edit (a new employee already defaults to "").
        emp.Department = cmbDept.Text; emp.Position = txtPosition.Text.Trim();
        emp.BankAccount = txtBankAccount.Text.Trim(); emp.CompanyCode = companyCode;
        emp.HireDate = hireDate; emp.IsActive = chkActive.Checked;
        emp.ExitDate = exitDate;
        emp.Education = txtEducation.Text.Trim();
        emp.AcademicDegree = txtAcademicDegree.Text.Trim();
        emp.MilitaryServiceStatus = cmbMilitaryStatus.Text;
        emp.MilitaryExemptionType = txtMilitaryExemption.Text.Trim();
        emp.MilitaryServiceEndDate = militaryEnd;
        string[] cols = ["#4A8CDC", "#8A64DC", "#38B464", "#DC8C32", "#C8508C", "#32BED2"];
        if (existing == null) emp.AvatarColor = cols[Random.Shared.Next(cols.Length)];

        // Correction mode never writes to the database from here: the caller stores the
        // corrected row back into the durable queue, and its own import step writes it.
        if (importCorrectionMode)
        {
            CorrectionResult = emp;
            DialogResult = DialogResult.OK;
            Close();
            return;
        }

        try { if (existing == null) EmployeeService.Create(emp); else EmployeeService.Update(emp); DialogResult = DialogResult.OK; Close(); }
        catch (Exception ex) { lblError.Text = ex.Message; }
    }
}
