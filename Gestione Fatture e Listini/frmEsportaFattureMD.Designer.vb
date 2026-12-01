<Global.Microsoft.VisualBasic.CompilerServices.DesignerGenerated()>
Partial Class frmEsportaFattureMD
    Inherits System.Windows.Forms.Form

    <System.Diagnostics.DebuggerNonUserCode()>
    Protected Overrides Sub Dispose(ByVal disposing As Boolean)
        Try
            If disposing AndAlso components IsNot Nothing Then
                components.Dispose()
            End If
        Finally
            MyBase.Dispose(disposing)
        End Try
    End Sub

    Private components As System.ComponentModel.IContainer

    <System.Diagnostics.DebuggerStepThrough()>
    Private Sub InitializeComponent()
        Me.pnlFiltri = New System.Windows.Forms.Panel()
        Me.rbDataFattura = New System.Windows.Forms.RadioButton()
        Me.rbDataImportazione = New System.Windows.Forms.RadioButton()
        Me.lblDal = New System.Windows.Forms.Label()
        Me.dtpDal = New System.Windows.Forms.DateTimePicker()
        Me.lblAl = New System.Windows.Forms.Label()
        Me.dtpAl = New System.Windows.Forms.DateTimePicker()
        Me.btnCarica = New System.Windows.Forms.Button()
        Me.chkSoloAnomalie = New System.Windows.Forms.CheckBox()
        Me.dgvAnteprima = New System.Windows.Forms.DataGridView()
        Me.pnlBasso = New System.Windows.Forms.Panel()
        Me.lblRiepilogo = New System.Windows.Forms.Label()
        Me.btnEsporta = New System.Windows.Forms.Button()
        Me.pnlFiltri.SuspendLayout()
        CType(Me.dgvAnteprima, System.ComponentModel.ISupportInitialize).BeginInit()
        Me.pnlBasso.SuspendLayout()
        Me.SuspendLayout()
        '
        'pnlFiltri
        '
        Me.pnlFiltri.Controls.Add(Me.rbDataFattura)
        Me.pnlFiltri.Controls.Add(Me.rbDataImportazione)
        Me.pnlFiltri.Controls.Add(Me.lblDal)
        Me.pnlFiltri.Controls.Add(Me.dtpDal)
        Me.pnlFiltri.Controls.Add(Me.lblAl)
        Me.pnlFiltri.Controls.Add(Me.dtpAl)
        Me.pnlFiltri.Controls.Add(Me.btnCarica)
        Me.pnlFiltri.Controls.Add(Me.chkSoloAnomalie)
        Me.pnlFiltri.Dock = System.Windows.Forms.DockStyle.Top
        Me.pnlFiltri.Location = New System.Drawing.Point(0, 0)
        Me.pnlFiltri.Name = "pnlFiltri"
        Me.pnlFiltri.Size = New System.Drawing.Size(1184, 52)
        Me.pnlFiltri.TabIndex = 0
        '
        'rbDataFattura
        '
        Me.rbDataFattura.AutoSize = True
        Me.rbDataFattura.Checked = True
        Me.rbDataFattura.Location = New System.Drawing.Point(12, 16)
        Me.rbDataFattura.Name = "rbDataFattura"
        Me.rbDataFattura.Size = New System.Drawing.Size(85, 17)
        Me.rbDataFattura.TabIndex = 0
        Me.rbDataFattura.TabStop = True
        Me.rbDataFattura.Text = "Data fattura"
        Me.rbDataFattura.UseVisualStyleBackColor = True
        '
        'rbDataImportazione
        '
        Me.rbDataImportazione.AutoSize = True
        Me.rbDataImportazione.Location = New System.Drawing.Point(110, 16)
        Me.rbDataImportazione.Name = "rbDataImportazione"
        Me.rbDataImportazione.Size = New System.Drawing.Size(112, 17)
        Me.rbDataImportazione.TabIndex = 1
        Me.rbDataImportazione.Text = "Data importazione"
        Me.rbDataImportazione.UseVisualStyleBackColor = True
        '
        'lblDal
        '
        Me.lblDal.AutoSize = True
        Me.lblDal.Location = New System.Drawing.Point(245, 18)
        Me.lblDal.Name = "lblDal"
        Me.lblDal.Size = New System.Drawing.Size(23, 13)
        Me.lblDal.TabIndex = 2
        Me.lblDal.Text = "Dal"
        '
        'dtpDal
        '
        Me.dtpDal.Format = System.Windows.Forms.DateTimePickerFormat.Short
        Me.dtpDal.Location = New System.Drawing.Point(274, 14)
        Me.dtpDal.Name = "dtpDal"
        Me.dtpDal.Size = New System.Drawing.Size(100, 20)
        Me.dtpDal.TabIndex = 3
        '
        'lblAl
        '
        Me.lblAl.AutoSize = True
        Me.lblAl.Location = New System.Drawing.Point(390, 18)
        Me.lblAl.Name = "lblAl"
        Me.lblAl.Size = New System.Drawing.Size(16, 13)
        Me.lblAl.TabIndex = 4
        Me.lblAl.Text = "Al"
        '
        'dtpAl
        '
        Me.dtpAl.Format = System.Windows.Forms.DateTimePickerFormat.Short
        Me.dtpAl.Location = New System.Drawing.Point(412, 14)
        Me.dtpAl.Name = "dtpAl"
        Me.dtpAl.Size = New System.Drawing.Size(100, 20)
        Me.dtpAl.TabIndex = 5
        '
        'btnCarica
        '
        Me.btnCarica.Location = New System.Drawing.Point(530, 11)
        Me.btnCarica.Name = "btnCarica"
        Me.btnCarica.Size = New System.Drawing.Size(110, 27)
        Me.btnCarica.TabIndex = 6
        Me.btnCarica.Text = "Carica fatture"
        Me.btnCarica.UseVisualStyleBackColor = True
        '
        'chkSoloAnomalie
        '
        Me.chkSoloAnomalie.AutoSize = True
        Me.chkSoloAnomalie.Location = New System.Drawing.Point(660, 17)
        Me.chkSoloAnomalie.Name = "chkSoloAnomalie"
        Me.chkSoloAnomalie.Size = New System.Drawing.Size(124, 17)
        Me.chkSoloAnomalie.TabIndex = 7
        Me.chkSoloAnomalie.Text = "Mostra solo anomalie"
        Me.chkSoloAnomalie.UseVisualStyleBackColor = True
        '
        'dgvAnteprima
        '
        Me.dgvAnteprima.AllowUserToAddRows = False
        Me.dgvAnteprima.AllowUserToDeleteRows = False
        Me.dgvAnteprima.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.AutoSize
        Me.dgvAnteprima.Dock = System.Windows.Forms.DockStyle.Fill
        Me.dgvAnteprima.Location = New System.Drawing.Point(0, 52)
        Me.dgvAnteprima.Name = "dgvAnteprima"
        Me.dgvAnteprima.ReadOnly = True
        Me.dgvAnteprima.RowHeadersVisible = False
        Me.dgvAnteprima.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect
        Me.dgvAnteprima.Size = New System.Drawing.Size(1184, 557)
        Me.dgvAnteprima.TabIndex = 1
        '
        'pnlBasso
        '
        Me.pnlBasso.Controls.Add(Me.lblRiepilogo)
        Me.pnlBasso.Controls.Add(Me.btnEsporta)
        Me.pnlBasso.Dock = System.Windows.Forms.DockStyle.Bottom
        Me.pnlBasso.Location = New System.Drawing.Point(0, 609)
        Me.pnlBasso.Name = "pnlBasso"
        Me.pnlBasso.Size = New System.Drawing.Size(1184, 52)
        Me.pnlBasso.TabIndex = 2
        '
        'lblRiepilogo
        '
        Me.lblRiepilogo.Anchor = CType(((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Left) _
            Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.lblRiepilogo.Location = New System.Drawing.Point(12, 18)
        Me.lblRiepilogo.Name = "lblRiepilogo"
        Me.lblRiepilogo.Size = New System.Drawing.Size(980, 18)
        Me.lblRiepilogo.TabIndex = 0
        '
        'btnEsporta
        '
        Me.btnEsporta.Anchor = CType((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.btnEsporta.Enabled = False
        Me.btnEsporta.Location = New System.Drawing.Point(1022, 11)
        Me.btnEsporta.Name = "btnEsporta"
        Me.btnEsporta.Size = New System.Drawing.Size(150, 30)
        Me.btnEsporta.TabIndex = 1
        Me.btnEsporta.Text = "Esporta file di testo..."
        Me.btnEsporta.UseVisualStyleBackColor = True
        '
        'frmEsportaFattureMD
        '
        Me.AutoScaleDimensions = New System.Drawing.SizeF(6.0!, 13.0!)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font
        Me.ClientSize = New System.Drawing.Size(1184, 661)
        Me.Controls.Add(Me.dgvAnteprima)
        Me.Controls.Add(Me.pnlBasso)
        Me.Controls.Add(Me.pnlFiltri)
        Me.MinimumSize = New System.Drawing.Size(900, 400)
        Me.Name = "frmEsportaFattureMD"
        Me.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent
        Me.Text = "Export fatture MD per contabilità"
        Me.pnlFiltri.ResumeLayout(False)
        Me.pnlFiltri.PerformLayout()
        CType(Me.dgvAnteprima, System.ComponentModel.ISupportInitialize).EndInit()
        Me.pnlBasso.ResumeLayout(False)
        Me.ResumeLayout(False)

    End Sub

    Friend WithEvents pnlFiltri As System.Windows.Forms.Panel
    Friend WithEvents rbDataFattura As System.Windows.Forms.RadioButton
    Friend WithEvents rbDataImportazione As System.Windows.Forms.RadioButton
    Friend WithEvents lblDal As System.Windows.Forms.Label
    Friend WithEvents dtpDal As System.Windows.Forms.DateTimePicker
    Friend WithEvents lblAl As System.Windows.Forms.Label
    Friend WithEvents dtpAl As System.Windows.Forms.DateTimePicker
    Friend WithEvents btnCarica As System.Windows.Forms.Button
    Friend WithEvents chkSoloAnomalie As System.Windows.Forms.CheckBox
    Friend WithEvents dgvAnteprima As System.Windows.Forms.DataGridView
    Friend WithEvents pnlBasso As System.Windows.Forms.Panel
    Friend WithEvents lblRiepilogo As System.Windows.Forms.Label
    Friend WithEvents btnEsporta As System.Windows.Forms.Button
End Class
