<Global.Microsoft.VisualBasic.CompilerServices.DesignerGenerated()>
Partial Class frmEliminaImportazioneListino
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
        Me.lblFiltro = New System.Windows.Forms.Label()
        Me.txtFiltro = New System.Windows.Forms.TextBox()
        Me.btnAggiorna = New System.Windows.Forms.Button()
        Me.dgvImportazioni = New System.Windows.Forms.DataGridView()
        Me.pnlBasso = New System.Windows.Forms.Panel()
        Me.lblRiepilogo = New System.Windows.Forms.Label()
        Me.btnElimina = New System.Windows.Forms.Button()
        Me.pnlFiltri.SuspendLayout()
        CType(Me.dgvImportazioni, System.ComponentModel.ISupportInitialize).BeginInit()
        Me.pnlBasso.SuspendLayout()
        Me.SuspendLayout()
        '
        'pnlFiltri
        '
        Me.pnlFiltri.Controls.Add(Me.lblFiltro)
        Me.pnlFiltri.Controls.Add(Me.txtFiltro)
        Me.pnlFiltri.Controls.Add(Me.btnAggiorna)
        Me.pnlFiltri.Dock = System.Windows.Forms.DockStyle.Top
        Me.pnlFiltri.Location = New System.Drawing.Point(0, 0)
        Me.pnlFiltri.Name = "pnlFiltri"
        Me.pnlFiltri.Size = New System.Drawing.Size(684, 46)
        Me.pnlFiltri.TabIndex = 0
        '
        'lblFiltro
        '
        Me.lblFiltro.AutoSize = True
        Me.lblFiltro.Location = New System.Drawing.Point(12, 16)
        Me.lblFiltro.Name = "lblFiltro"
        Me.lblFiltro.Size = New System.Drawing.Size(116, 13)
        Me.lblFiltro.TabIndex = 0
        Me.lblFiltro.Text = "Cerca fornitore o tipo:"
        '
        'txtFiltro
        '
        Me.txtFiltro.Location = New System.Drawing.Point(134, 13)
        Me.txtFiltro.Name = "txtFiltro"
        Me.txtFiltro.Size = New System.Drawing.Size(200, 20)
        Me.txtFiltro.TabIndex = 1
        '
        'btnAggiorna
        '
        Me.btnAggiorna.Location = New System.Drawing.Point(350, 10)
        Me.btnAggiorna.Name = "btnAggiorna"
        Me.btnAggiorna.Size = New System.Drawing.Size(100, 26)
        Me.btnAggiorna.TabIndex = 2
        Me.btnAggiorna.Text = "Aggiorna"
        Me.btnAggiorna.UseVisualStyleBackColor = True
        '
        'dgvImportazioni
        '
        Me.dgvImportazioni.AllowUserToAddRows = False
        Me.dgvImportazioni.AllowUserToDeleteRows = False
        Me.dgvImportazioni.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.AutoSize
        Me.dgvImportazioni.Dock = System.Windows.Forms.DockStyle.Fill
        Me.dgvImportazioni.Location = New System.Drawing.Point(0, 46)
        Me.dgvImportazioni.MultiSelect = False
        Me.dgvImportazioni.Name = "dgvImportazioni"
        Me.dgvImportazioni.ReadOnly = True
        Me.dgvImportazioni.RowHeadersVisible = False
        Me.dgvImportazioni.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect
        Me.dgvImportazioni.Size = New System.Drawing.Size(684, 463)
        Me.dgvImportazioni.TabIndex = 1
        '
        'pnlBasso
        '
        Me.pnlBasso.Controls.Add(Me.lblRiepilogo)
        Me.pnlBasso.Controls.Add(Me.btnElimina)
        Me.pnlBasso.Dock = System.Windows.Forms.DockStyle.Bottom
        Me.pnlBasso.Location = New System.Drawing.Point(0, 509)
        Me.pnlBasso.Name = "pnlBasso"
        Me.pnlBasso.Size = New System.Drawing.Size(684, 52)
        Me.pnlBasso.TabIndex = 2
        '
        'lblRiepilogo
        '
        Me.lblRiepilogo.Anchor = CType(((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Left) _
            Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.lblRiepilogo.Location = New System.Drawing.Point(12, 18)
        Me.lblRiepilogo.Name = "lblRiepilogo"
        Me.lblRiepilogo.Size = New System.Drawing.Size(440, 18)
        Me.lblRiepilogo.TabIndex = 0
        '
        'btnElimina
        '
        Me.btnElimina.Anchor = CType((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.btnElimina.Enabled = False
        Me.btnElimina.Location = New System.Drawing.Point(462, 11)
        Me.btnElimina.Name = "btnElimina"
        Me.btnElimina.Size = New System.Drawing.Size(210, 30)
        Me.btnElimina.TabIndex = 1
        Me.btnElimina.Text = "ELIMINA IMPORTAZIONE SELEZIONATA"
        Me.btnElimina.UseVisualStyleBackColor = True
        '
        'frmEliminaImportazioneListino
        '
        Me.AutoScaleDimensions = New System.Drawing.SizeF(6.0!, 13.0!)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font
        Me.ClientSize = New System.Drawing.Size(684, 561)
        Me.Controls.Add(Me.dgvImportazioni)
        Me.Controls.Add(Me.pnlBasso)
        Me.Controls.Add(Me.pnlFiltri)
        Me.MinimumSize = New System.Drawing.Size(600, 400)
        Me.Name = "frmEliminaImportazioneListino"
        Me.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent
        Me.Text = "Elimina importazione listino AS400"
        Me.pnlFiltri.ResumeLayout(False)
        Me.pnlFiltri.PerformLayout()
        CType(Me.dgvImportazioni, System.ComponentModel.ISupportInitialize).EndInit()
        Me.pnlBasso.ResumeLayout(False)
        Me.ResumeLayout(False)

    End Sub

    Friend WithEvents pnlFiltri As System.Windows.Forms.Panel
    Friend WithEvents lblFiltro As System.Windows.Forms.Label
    Friend WithEvents txtFiltro As System.Windows.Forms.TextBox
    Friend WithEvents btnAggiorna As System.Windows.Forms.Button
    Friend WithEvents dgvImportazioni As System.Windows.Forms.DataGridView
    Friend WithEvents pnlBasso As System.Windows.Forms.Panel
    Friend WithEvents lblRiepilogo As System.Windows.Forms.Label
    Friend WithEvents btnElimina As System.Windows.Forms.Button
End Class
