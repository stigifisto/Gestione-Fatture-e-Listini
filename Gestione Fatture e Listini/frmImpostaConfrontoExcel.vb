Imports System.Text.RegularExpressions

''' <summary>
''' Scelta, nel file Excel del fornitore, del foglio, della colonna con il numero DDT, della
''' colonna con l'importo e della riga da cui iniziare il confronto, con l'anteprima del foglio
''' (colonne A, B, C... e righe numerate come in Excel; clic destro su una cella per sceglierla). Prova a riconoscere da sé la riga di
''' intestazione cercando parole come "DDT"/"bolla" e "importo"/"imponibile".
''' </summary>
Public Class frmImpostaConfrontoExcel
    Inherits Form

    Private Const RigheAnteprima As Integer = 200

    Private ReadOnly fogli As DataSet
    Private ReadOnly cmbFoglio As New ComboBox With {.DropDownStyle = ComboBoxStyle.DropDownList, .Width = 180}
    Private ReadOnly cmbColonnaDdt As New ComboBox With {.DropDownStyle = ComboBoxStyle.DropDownList, .Width = 60}
    Private ReadOnly cmbColonnaImporto As New ComboBox With {.DropDownStyle = ComboBoxStyle.DropDownList, .Width = 60}
    Private ReadOnly nudRiga As New NumericUpDown With {.Minimum = 1, .Maximum = 1000000, .Width = 70}
    Private ReadOnly dgvAnteprima As New DataGridView With {
        .Dock = DockStyle.Fill, .ReadOnly = True, .AllowUserToAddRows = False, .AllowUserToDeleteRows = False,
        .SelectionMode = DataGridViewSelectionMode.CellSelect, .RowHeadersWidth = 60}
    Private ReadOnly lblAiuto As New Label With {
        .AutoSize = True,
        .Text = "Suggerimento: clic destro su una cella dell'anteprima per sceglierne la colonna o la riga. " &
                "Colonna DDT in azzurro, importo in verde, righe escluse in grigio."}
    Private ReadOnly menuCella As New ContextMenuStrip()
    Private cellaMenu As (Riga As Integer, Colonna As Integer)

    Public ReadOnly Property Foglio As DataTable
        Get
            Return fogli.Tables(cmbFoglio.SelectedIndex)
        End Get
    End Property
    Public ReadOnly Property ColonnaDdt As Integer
        Get
            Return cmbColonnaDdt.SelectedIndex
        End Get
    End Property
    Public ReadOnly Property ColonnaImporto As Integer
        Get
            Return cmbColonnaImporto.SelectedIndex
        End Get
    End Property
    Public ReadOnly Property RigaIniziale As Integer
        Get
            Return CInt(nudRiga.Value)
        End Get
    End Property
    Public ReadOnly Property Descrizione As String
        Get
            Return $"foglio '{Foglio.TableName}', DDT in colonna {LetteraColonna(ColonnaDdt)}, importo in colonna {LetteraColonna(ColonnaImporto)}, dalla riga {RigaIniziale}"
        End Get
    End Property

    Public Sub New(fileExcel As DataSet, nomeFile As String)
        fogli = fileExcel
        Text = "Confronto con " & nomeFile
        ClientSize = New Size(900, 560)
        MinimumSize = New Size(700, 400)
        StartPosition = FormStartPosition.CenterParent

        Dim pnlAlto As New FlowLayoutPanel With {.Dock = DockStyle.Top, .Height = 64, .Padding = New Padding(8, 8, 8, 0), .WrapContents = True}
        pnlAlto.Controls.AddRange(New Control() {
            Etichetta("Foglio:"), cmbFoglio,
            Etichetta("Colonna numero DDT:"), cmbColonnaDdt,
            Etichetta("Colonna importo:"), cmbColonnaImporto,
            Etichetta("Dalla riga:"), nudRiga})
        pnlAlto.SetFlowBreak(nudRiga, True)
        pnlAlto.Controls.Add(lblAiuto)

        Dim btnOk As New Button With {.Text = "CONFRONTA", .Width = 120, .Height = 28, .DialogResult = DialogResult.OK}
        Dim btnAnnulla As New Button With {.Text = "Annulla", .Width = 90, .Height = 28, .DialogResult = DialogResult.Cancel}
        Dim pnlBasso As New FlowLayoutPanel With {.Dock = DockStyle.Bottom, .Height = 42, .FlowDirection = FlowDirection.RightToLeft, .Padding = New Padding(8, 6, 8, 0)}
        pnlBasso.Controls.AddRange(New Control() {btnAnnulla, btnOk})
        AcceptButton = btnOk
        CancelButton = btnAnnulla

        Controls.Add(dgvAnteprima)
        Controls.Add(pnlBasso)
        Controls.Add(pnlAlto)

        For Each t As DataTable In fogli.Tables
            cmbFoglio.Items.Add(t.TableName)
        Next
        AddHandler cmbFoglio.SelectedIndexChanged, AddressOf CambioFoglio
        AddHandler cmbColonnaDdt.SelectedIndexChanged, AddressOf EvidenziaScelte
        AddHandler cmbColonnaImporto.SelectedIndexChanged, AddressOf EvidenziaScelte
        AddHandler nudRiga.ValueChanged, AddressOf EvidenziaScelte
        AddHandler dgvAnteprima.CellMouseClick, AddressOf ClicCella
        menuCella.Items.Add("Colonna numero DDT", Nothing, Sub() cmbColonnaDdt.SelectedIndex = cellaMenu.Colonna)
        menuCella.Items.Add("Colonna importo", Nothing, Sub() cmbColonnaImporto.SelectedIndex = cellaMenu.Colonna)
        menuCella.Items.Add("Inizia da questa riga", Nothing, Sub() nudRiga.Value = Math.Min(cellaMenu.Riga + 1, nudRiga.Maximum))
        AddHandler btnOk.Click, AddressOf ConfermaClick

        If cmbFoglio.Items.Count > 0 Then cmbFoglio.SelectedIndex = 0
    End Sub

    Private Shared Function Etichetta(testo As String) As Label
        Return New Label With {.Text = testo, .AutoSize = True, .Margin = New Padding(8, 6, 2, 0)}
    End Function

    Private Sub CambioFoglio(sender As Object, e As EventArgs)
        Dim t As DataTable = Foglio
        Dim anteprima As New DataTable()
        For c As Integer = 0 To t.Columns.Count - 1
            anteprima.Columns.Add(LetteraColonna(c), GetType(String))
        Next
        For r As Integer = 0 To Math.Min(t.Rows.Count, RigheAnteprima) - 1
            anteprima.Rows.Add(t.Rows(r).ItemArray.Select(Function(v) If(v Is DBNull.Value, "", v.ToString())).Cast(Of Object).ToArray())
        Next
        dgvAnteprima.DataSource = anteprima
        For Each col As DataGridViewColumn In dgvAnteprima.Columns
            col.SortMode = DataGridViewColumnSortMode.NotSortable
        Next
        For r As Integer = 0 To dgvAnteprima.Rows.Count - 1
            dgvAnteprima.Rows(r).HeaderCell.Value = (r + 1).ToString()
        Next

        Dim lettere = Enumerable.Range(0, t.Columns.Count).Select(Function(c) CObj(LetteraColonna(c))).ToArray()
        cmbColonnaDdt.Items.Clear() : cmbColonnaDdt.Items.AddRange(lettere)
        cmbColonnaImporto.Items.Clear() : cmbColonnaImporto.Items.AddRange(lettere)
        nudRiga.Maximum = Math.Max(1, t.Rows.Count)
        RiconosciIntestazione(t)
        EvidenziaScelte(Nothing, EventArgs.Empty)
    End Sub

    ' Priorità della colonna con il numero DDT, dalla più alta: "N Bolla", "N. bolla", "Numero bolla"
    ' (o DDT), poi "Bolla"/"DDT" da soli, infine "Documento"/"N. doc". Le colonne di data sono escluse.
    Private Shared ReadOnly reNumeroBolla As New Regex("\b(numero|num|nr|n)(?![a-z])\.?\s*°?\.?\s*(bolla|bolle|ddt|d\.d\.t\.?)", RegexOptions.IgnoreCase)
    Private Shared ReadOnly reBolla As New Regex("bolla|bolle|\bddt\b|d\.d\.t", RegexOptions.IgnoreCase)
    Private Shared ReadOnly reDocumento As New Regex("documento|\bn\.?\s*doc|num.*doc", RegexOptions.IgnoreCase)

    Private Shared Function PunteggioColonnaDdt(testo As String) As Integer
        If testo.ToLower().Contains("data") Then Return 0
        If reNumeroBolla.IsMatch(testo) Then Return 3
        If reBolla.IsMatch(testo) Then Return 2
        If reDocumento.IsMatch(testo) Then Return 1
        Return 0
    End Function

    ' Cerca nelle prime righe un'intestazione con una colonna DDT e una colonna importo
    Private Sub RiconosciIntestazione(t As DataTable)
        Dim reImporto As New Regex("import|imponibile|totale|valore|netto|ammontare", RegexOptions.IgnoreCase)
        For r As Integer = 0 To Math.Min(t.Rows.Count, 30) - 1
            Dim colDdt As Integer = -1, colImp As Integer = -1, migliore As Integer = 0
            For c As Integer = 0 To t.Columns.Count - 1
                Dim testo As String = If(t.Rows(r)(c) Is DBNull.Value, "", t.Rows(r)(c).ToString())
                If testo = "" OrElse testo.Length > 40 Then Continue For
                Dim punteggio As Integer = PunteggioColonnaDdt(testo)
                If punteggio > migliore Then
                    migliore = punteggio
                    colDdt = c
                ElseIf punteggio = 0 AndAlso reImporto.IsMatch(testo) Then
                    colImp = c ' l'ultima colonna importo della riga, di solito il totale
                End If
            Next
            If colDdt >= 0 AndAlso colImp >= 0 Then
                cmbColonnaDdt.SelectedIndex = colDdt
                cmbColonnaImporto.SelectedIndex = colImp
                nudRiga.Value = Math.Min(r + 2, nudRiga.Maximum)
                Return
            End If
        Next
        If t.Columns.Count > 0 Then cmbColonnaDdt.SelectedIndex = 0
        If t.Columns.Count > 1 Then cmbColonnaImporto.SelectedIndex = 1
        nudRiga.Value = 1
    End Sub

    Private Sub ClicCella(sender As Object, e As DataGridViewCellMouseEventArgs)
        If e.Button <> MouseButtons.Right OrElse e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
        cellaMenu = (e.RowIndex, e.ColumnIndex)
        dgvAnteprima.CurrentCell = dgvAnteprima(e.ColumnIndex, e.RowIndex)
        menuCella.Show(Cursor.Position)
    End Sub

    Private Sub EvidenziaScelte(sender As Object, e As EventArgs)
        If dgvAnteprima.Columns.Count = 0 Then Return
        For Each col As DataGridViewColumn In dgvAnteprima.Columns
            col.DefaultCellStyle.BackColor = If(col.Index = ColonnaDdt, Color.FromArgb(220, 235, 255),
                                              If(col.Index = ColonnaImporto, Color.FromArgb(225, 245, 225), Color.Empty))
        Next
        For Each row As DataGridViewRow In dgvAnteprima.Rows
            row.DefaultCellStyle.ForeColor = If(row.Index + 1 < RigaIniziale, Color.Silver, Color.Empty)
        Next
    End Sub

    Private Sub ConfermaClick(sender As Object, e As EventArgs)
        If ColonnaDdt < 0 OrElse ColonnaImporto < 0 OrElse ColonnaDdt = ColonnaImporto Then
            MessageBox.Show("Scegli due colonne diverse per il numero DDT e per l'importo.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning)
            DialogResult = DialogResult.None
        End If
    End Sub

End Class
