Imports System.Data.SqlClient
Imports System.Globalization
Imports System.Text.RegularExpressions
Imports ExcelDataReader
Imports OfficeOpenXml
Imports OfficeOpenXml.Style

''' <summary>
''' Lista dei DDT di una fattura elettronica con il relativo importo, esportabile in Excel e
''' confrontabile con l'analoga lista fornita dal fornitore in un file Excel.
''' L'importo di un DDT è la somma delle righe collegate (Fatture_DDT.RiferimentoNumeroLinea =
''' Fatture_Righe.NumeroLinea). Se la fattura ha un solo DDT, le righe senza riferimento vanno a
''' quel DDT; altrimenti finiscono in "Righe senza DDT".
''' </summary>
Public Module ModuloConfrontoDdtFattura

    Public Const EtichettaSenzaDdt As String = "(righe senza DDT)"
    Private Const Tolleranza As Decimal = 0.01D

    Public Class DdtFattura
        Public Property Numero As String
        Public Property Data As Date?
        Public Property Righe As Integer
        Public Property Imponibile As Decimal?
        Public Property TotaleIvato As Decimal?
        Public Property Nota As String = ""

        Public ReadOnly Property Importo(ivato As Boolean) As Decimal?
            Get
                Return If(ivato, TotaleIvato, Imponibile)
            End Get
        End Property
    End Class

    Public Class TestataFattura
        Public Property IdFattura As Integer
        Public Property Fornitore As String
        Public Property NumeroFattura As String
        Public Property DataFattura As Date
        Public Property TotaleDocumento As Decimal
    End Class

    Public Class RigaFileFornitore
        Public Property Numero As String
        Public Property Importo As Decimal
        Public Property RigheExcel As New List(Of Integer)
    End Class

    Public Class RigaConfronto
        Public Property NumeroFattura As String = ""
        Public Property DataDdt As Date?
        Public Property ImportoFattura As Decimal?
        Public Property NumeroFile As String = ""
        Public Property RigheFile As String = ""
        Public Property ImportoFile As Decimal?
        Public Property Differenza As Decimal?
        Public Property Esito As String = ""
    End Class

    Public Const EsitoOk As String = "OK"
    Public Const EsitoDifferenza As String = "Importo diverso"
    Public Const EsitoSoloFattura As String = "Solo in fattura"
    Public Const EsitoSoloFile As String = "Solo nel file fornitore"
    Public Const EsitoNonDeterminabile As String = "Importo fattura non determinabile"

    ' -----------------------------------------------------------------------
    ' DDT della fattura
    ' -----------------------------------------------------------------------

    Public Function CaricaTestata(idFattura As Integer) As TestataFattura
        Using conn As New SqlConnection(ModuloImportFattureXml.connectionString)
            conn.Open()
            Using cmd As New SqlCommand(
                "SELECT CedenteDenominazione, NumeroFattura, DataFattura, ImportoTotaleDocumento FROM Fatture_Testate WHERE ID_Fattura = @id", conn)
                cmd.Parameters.AddWithValue("@id", idFattura)
                Using rd = cmd.ExecuteReader()
                    If Not rd.Read() Then Throw New InvalidOperationException($"Fattura {idFattura} non trovata.")
                    Return New TestataFattura With {
                        .IdFattura = idFattura,
                        .Fornitore = rd("CedenteDenominazione").ToString(),
                        .NumeroFattura = rd("NumeroFattura").ToString(),
                        .DataFattura = CDate(rd("DataFattura")),
                        .TotaleDocumento = If(rd("ImportoTotaleDocumento") Is DBNull.Value, 0D, CDec(rd("ImportoTotaleDocumento")))}
                End Using
            End Using
        End Using
    End Function

    Public Function CaricaDdtFattura(idFattura As Integer) As List(Of DdtFattura)
        Dim dtDdt As New DataTable(), dtRighe As New DataTable()
        Using conn As New SqlConnection(ModuloImportFattureXml.connectionString)
            conn.Open()
            Using cmd As New SqlCommand(
                "SELECT NumeroDDT, DataDDT, MAX(CASE WHEN RiferimentoNumeroLinea IS NULL THEN 1 ELSE 0 END) AS SenzaRiferimenti " &
                "FROM Fatture_DDT WHERE ID_Fattura = @id GROUP BY NumeroDDT, DataDDT ORDER BY DataDDT, NumeroDDT", conn)
                cmd.Parameters.AddWithValue("@id", idFattura)
                dtDdt.Load(cmd.ExecuteReader())
            End Using
            ' Per ogni riga il primo DDT collegato; una riga collegata a più DDT viene contata una sola volta
            Using cmd As New SqlCommand(
                "SELECT r.NumeroLinea, r.PrezzoTotale, r.AliquotaIVA, d.NumeroDDT, d.DataDDT, " &
                "(SELECT COUNT(*) FROM Fatture_DDT d2 WHERE d2.ID_Fattura = r.ID_Fattura AND d2.RiferimentoNumeroLinea = r.NumeroLinea) AS NumDdt " &
                "FROM Fatture_Righe r " &
                "OUTER APPLY (SELECT TOP 1 d.NumeroDDT, d.DataDDT FROM Fatture_DDT d " &
                "             WHERE d.ID_Fattura = r.ID_Fattura AND d.RiferimentoNumeroLinea = r.NumeroLinea " &
                "             ORDER BY d.DataDDT, d.NumeroDDT) d " &
                "WHERE r.ID_Fattura = @id", conn)
                cmd.Parameters.AddWithValue("@id", idFattura)
                dtRighe.Load(cmd.ExecuteReader())
            End Using
        End Using

        Dim elenco As New List(Of DdtFattura)()
        Dim perChiave As New Dictionary(Of String, DdtFattura)()
        For Each r As DataRow In dtDdt.Rows
            Dim ddt As New DdtFattura With {
                .Numero = r("NumeroDDT").ToString().Trim(),
                .Data = If(r("DataDDT") Is DBNull.Value, CType(Nothing, Date?), CDate(r("DataDDT")))}
            ddt.Nota = If(CInt(r("SenzaRiferimenti")) = 1, "senza riferimento alle righe", "")
            elenco.Add(ddt)
            perChiave(ChiaveDdt(ddt.Numero, ddt.Data)) = ddt
        Next

        Dim unicoDdt As DdtFattura = If(elenco.Count = 1, elenco(0), Nothing)
        Dim senzaDdt As New DdtFattura With {.Numero = EtichettaSenzaDdt}

        For Each r As DataRow In dtRighe.Rows
            Dim destinazione As DdtFattura
            If r("NumeroDDT") IsNot DBNull.Value Then
                destinazione = perChiave(ChiaveDdt(r("NumeroDDT").ToString().Trim(),
                                                   If(r("DataDDT") Is DBNull.Value, CType(Nothing, Date?), CDate(r("DataDDT")))))
                If CInt(r("NumDdt")) > 1 AndAlso Not destinazione.Nota.Contains("righe riferite") Then
                    destinazione.Nota = AggiungiNota(destinazione.Nota, "righe riferite anche ad altri DDT")
                End If
            ElseIf unicoDdt IsNot Nothing Then
                destinazione = unicoDdt
            Else
                destinazione = senzaDdt
            End If

            Dim totale As Decimal = If(r("PrezzoTotale") Is DBNull.Value, 0D, CDec(r("PrezzoTotale")))
            Dim aliquota As Decimal = If(r("AliquotaIVA") Is DBNull.Value, 0D, CDec(r("AliquotaIVA")))
            destinazione.Righe += 1
            destinazione.Imponibile = If(destinazione.Imponibile, 0D) + totale
            destinazione.TotaleIvato = If(destinazione.TotaleIvato, 0D) + totale * (1 + aliquota / 100D)
        Next

        For Each ddt In elenco
            If ddt.Righe = 0 Then
                ' Senza righe collegate l'importo è 0 se i riferimenti ci sono, altrimenti non si può sapere
                If ddt.Nota.Contains("senza riferimento") Then
                    ddt.Nota = "senza riferimento alle righe: importo non determinabile"
                Else
                    ddt.Imponibile = 0D
                    ddt.TotaleIvato = 0D
                End If
            End If
        Next
        ' Le righe a importo zero senza DDT (es. righe descrittive) non servono al confronto
        If senzaDdt.Righe > 0 AndAlso (senzaDdt.Imponibile <> 0D OrElse senzaDdt.TotaleIvato <> 0D) Then elenco.Add(senzaDdt)

        For Each ddt In elenco
            If ddt.Imponibile.HasValue Then ddt.Imponibile = Math.Round(ddt.Imponibile.Value, 2, MidpointRounding.AwayFromZero)
            If ddt.TotaleIvato.HasValue Then ddt.TotaleIvato = Math.Round(ddt.TotaleIvato.Value, 2, MidpointRounding.AwayFromZero)
        Next
        Return elenco
    End Function

    Private Function ChiaveDdt(numero As String, data As Date?) As String
        Return numero & "|" & If(data.HasValue, data.Value.ToString("yyyyMMdd"), "")
    End Function

    Private Function AggiungiNota(nota As String, testo As String) As String
        Return If(nota = "", testo, nota & "; " & testo)
    End Function

    ' -----------------------------------------------------------------------
    ' File del fornitore
    ' -----------------------------------------------------------------------

    ''' <summary>Legge tutti i fogli del file (xls o xlsx) come tabelle di testo grezzo.</summary>
    Public Function LeggiFileExcel(percorso As String) As DataSet
        Using stream As IO.FileStream = IO.File.Open(percorso, IO.FileMode.Open, IO.FileAccess.Read, IO.FileShare.ReadWrite)
            Using reader As IExcelDataReader = ExcelReaderFactory.CreateReader(stream)
                Return reader.AsDataSet()
            End Using
        End Using
    End Function

    ''' <summary>Nome di colonna Excel (0 -> A, 26 -> AA).</summary>
    Public Function LetteraColonna(indice As Integer) As String
        Dim s As String = ""
        Dim n As Integer = indice + 1
        While n > 0
            Dim resto As Integer = (n - 1) Mod 26
            s = ChrW(65 + resto) & s
            n = (n - 1) \ 26
        End While
        Return s
    End Function

    ''' <summary>
    ''' Estrae dal foglio le coppie numero DDT / importo, dalla riga indicata (1 = prima riga del
    ''' foglio) in giù. Le righe senza numero vengono ignorate, quelle con numero ma importo non
    ''' numerico sono restituite in righeScartate. Più righe con lo stesso numero vengono sommate.
    ''' </summary>
    Public Function EstraiRigheFile(foglio As DataTable, colonnaDdt As Integer, colonnaImporto As Integer, rigaIniziale As Integer,
                                    righeScartate As List(Of String)) As List(Of RigaFileFornitore)
        Dim perNumero As New Dictionary(Of String, RigaFileFornitore)(StringComparer.OrdinalIgnoreCase)
        Dim risultato As New List(Of RigaFileFornitore)()

        For i As Integer = Math.Max(rigaIniziale - 1, 0) To foglio.Rows.Count - 1
            Dim numero As String = TestoCella(foglio.Rows(i)(colonnaDdt))
            If numero = "" Then Continue For
            Dim valore As Object = foglio.Rows(i)(colonnaImporto)
            Dim importo As Decimal
            If Not ConvertiImporto(valore, importo) Then
                righeScartate.Add($"riga {i + 1}: DDT '{numero}', importo '{TestoCella(valore)}' non numerico")
                Continue For
            End If

            Dim chiave As String = NormalizzaAlfanumerico(numero)
            Dim riga As RigaFileFornitore = Nothing
            If Not perNumero.TryGetValue(chiave, riga) Then
                riga = New RigaFileFornitore With {.Numero = numero}
                perNumero(chiave) = riga
                risultato.Add(riga)
            End If
            riga.Importo += importo
            riga.RigheExcel.Add(i + 1)
        Next
        Return risultato
    End Function

    Private Function TestoCella(valore As Object) As String
        If valore Is Nothing OrElse valore Is DBNull.Value Then Return ""
        If TypeOf valore Is Double Then
            Dim d As Double = CDbl(valore)
            If d = Math.Floor(d) AndAlso Math.Abs(d) < 1.0E+15 Then Return CLng(d).ToString(CultureInfo.InvariantCulture)
            Return d.ToString(CultureInfo.InvariantCulture)
        End If
        Return valore.ToString().Trim()
    End Function

    Private Function ConvertiImporto(valore As Object, ByRef importo As Decimal) As Boolean
        If valore Is Nothing OrElse valore Is DBNull.Value Then Return False
        If TypeOf valore Is Double OrElse TypeOf valore Is Decimal OrElse TypeOf valore Is Integer Then
            importo = Convert.ToDecimal(valore)
            Return True
        End If
        Dim testo As String = valore.ToString().Trim().Replace("€", "").Replace(" ", "")
        If testo = "" Then Return False
        ' Formato italiano (1.234,56) prima, poi internazionale (1234.56)
        If testo.Contains(",") Then
            Return Decimal.TryParse(testo, NumberStyles.Number, CultureInfo.GetCultureInfo("it-IT"), importo)
        End If
        Return Decimal.TryParse(testo, NumberStyles.Number, CultureInfo.InvariantCulture, importo)
    End Function

    ' -----------------------------------------------------------------------
    ' Confronto
    ' -----------------------------------------------------------------------

    ''' <summary>
    ''' Abbina i DDT della fattura alle righe del file. Il numero DDT si scrive spesso in modo
    ''' diverso (es. "SI/0/470300" in fattura, "470300" nel file): si prova in ordine il numero
    ''' completo, le sole cifre, il gruppo di cifre più lungo e l'ultimo gruppo di cifre, sempre
    ''' senza zeri iniziali, e si abbina solo quando il candidato nel file è uno solo.
    ''' </summary>
    Public Function Confronta(ddtFattura As List(Of DdtFattura), righeFile As List(Of RigaFileFornitore), ivato As Boolean) As List(Of RigaConfronto)
        Dim risultato As New List(Of RigaConfronto)()
        Dim abbinate As New HashSet(Of RigaFileFornitore)()

        Dim normalizzazioni As New List(Of Func(Of String, String)) From {
            AddressOf NormalizzaAlfanumerico, AddressOf SoloCifre, AddressOf GruppoCifrePiuLungo, AddressOf UltimoGruppoCifre}
        ' Per ogni normalizzazione: chiave -> righe del file con quella chiave
        Dim indici = normalizzazioni.Select(
            Function(n) righeFile.GroupBy(Function(f) n(f.Numero)).Where(Function(g) g.Key <> "").
                ToDictionary(Function(g) g.Key, Function(g) g.ToList())).ToList()

        For Each ddt In ddtFattura
            Dim rc As New RigaConfronto With {
                .NumeroFattura = ddt.Numero, .DataDdt = ddt.Data, .ImportoFattura = ddt.Importo(ivato)}
            risultato.Add(rc)
            If ddt.Numero = EtichettaSenzaDdt Then
                rc.Esito = EsitoSoloFattura
                Continue For
            End If

            Dim trovata As RigaFileFornitore = Nothing
            For k As Integer = 0 To normalizzazioni.Count - 1
                Dim chiave As String = normalizzazioni(k)(ddt.Numero)
                Dim conChiave As List(Of RigaFileFornitore) = Nothing
                If chiave = "" OrElse Not indici(k).TryGetValue(chiave, conChiave) Then Continue For
                Dim candidati = conChiave.Where(Function(f) Not abbinate.Contains(f)).ToList()
                If candidati.Count = 1 Then
                    trovata = candidati(0)
                    Exit For
                End If
            Next

            If trovata Is Nothing Then
                rc.Esito = EsitoSoloFattura
                Continue For
            End If
            abbinate.Add(trovata)
            rc.NumeroFile = trovata.Numero
            rc.RigheFile = String.Join(", ", trovata.RigheExcel)
            rc.ImportoFile = trovata.Importo
            If Not rc.ImportoFattura.HasValue Then
                rc.Esito = EsitoNonDeterminabile
            Else
                rc.Differenza = rc.ImportoFattura.Value - trovata.Importo
                rc.Esito = If(Math.Abs(rc.Differenza.Value) <= Tolleranza, EsitoOk, EsitoDifferenza)
            End If
        Next

        For Each f In righeFile.Where(Function(x) Not abbinate.Contains(x))
            risultato.Add(New RigaConfronto With {
                .NumeroFile = f.Numero, .RigheFile = String.Join(", ", f.RigheExcel), .ImportoFile = f.Importo, .Esito = EsitoSoloFile})
        Next
        Return risultato
    End Function

    Private Function NormalizzaAlfanumerico(numero As String) As String
        Return SenzaZeri(Regex.Replace(numero.ToUpperInvariant(), "[^A-Z0-9]", ""))
    End Function

    Private Function SoloCifre(numero As String) As String
        Return SenzaZeri(Regex.Replace(numero, "\D", ""))
    End Function

    Private Function GruppoCifrePiuLungo(numero As String) As String
        Dim gruppi = Regex.Matches(numero, "\d+").Cast(Of Match)().Select(Function(m) m.Value).ToList()
        If gruppi.Count = 0 Then Return ""
        Return SenzaZeri(gruppi.OrderByDescending(Function(g) g.TrimStart("0"c).Length).First())
    End Function

    Private Function UltimoGruppoCifre(numero As String) As String
        Dim gruppi = Regex.Matches(numero, "\d+")
        If gruppi.Count = 0 Then Return ""
        Return SenzaZeri(gruppi(gruppi.Count - 1).Value)
    End Function

    Private Function SenzaZeri(s As String) As String
        Dim t As String = s.TrimStart("0"c)
        Return If(t = "" AndAlso s <> "", "0", t)
    End Function

    ' -----------------------------------------------------------------------
    ' Export Excel
    ' -----------------------------------------------------------------------

    Public Sub EsportaExcel(percorso As String, testata As TestataFattura, ddt As List(Of DdtFattura),
                            confronto As List(Of RigaConfronto), descrizioneConfronto As String)
        Using package As New ExcelPackage()
            Dim ws = package.Workbook.Worksheets.Add("DDT fattura")
            Dim riga As Integer = ScriviIntestazione(ws, testata, "Elenco DDT della fattura")

            ScriviTitoli(ws, riga, {"Numero DDT", "Data DDT", "Righe", "Imponibile", "Totale IVA inclusa", "Note"})
            Dim primaRiga As Integer = riga + 1
            For Each d In ddt
                riga += 1
                ws.Cells(riga, 1).Value = d.Numero
                If d.Data.HasValue Then ws.Cells(riga, 2).Value = d.Data.Value
                ws.Cells(riga, 3).Value = d.Righe
                If d.Imponibile.HasValue Then ws.Cells(riga, 4).Value = d.Imponibile.Value
                If d.TotaleIvato.HasValue Then ws.Cells(riga, 5).Value = d.TotaleIvato.Value
                ws.Cells(riga, 6).Value = d.Nota
            Next
            riga += 1
            ws.Cells(riga, 1).Value = "TOTALE"
            ws.Cells(riga, 3).Formula = $"SUM(C{primaRiga}:C{riga - 1})"
            ws.Cells(riga, 4).Formula = $"SUM(D{primaRiga}:D{riga - 1})"
            ws.Cells(riga, 5).Formula = $"SUM(E{primaRiga}:E{riga - 1})"
            ws.Cells(riga, 1, riga, 6).Style.Font.Bold = True
            ws.Cells(riga, 1, riga, 6).Style.Border.Top.Style = ExcelBorderStyle.Thin
            ws.Cells(primaRiga, 2, riga, 2).Style.Numberformat.Format = "dd/mm/yyyy"
            ws.Cells(primaRiga, 4, riga, 5).Style.Numberformat.Format = "#,##0.00"
            ws.View.FreezePanes(primaRiga, 1)
            ws.Cells(ws.Dimension.Address).AutoFitColumns()

            If confronto IsNot Nothing Then
                Dim wc = package.Workbook.Worksheets.Add("Confronto")
                riga = ScriviIntestazione(wc, testata, "Confronto con il file del fornitore: " & descrizioneConfronto)
                ScriviTitoli(wc, riga, {"DDT fattura", "Data DDT", "Importo fattura", "DDT file fornitore", "Righe file", "Importo file", "Differenza", "Esito"})
                primaRiga = riga + 1
                For Each c In confronto
                    riga += 1
                    wc.Cells(riga, 1).Value = c.NumeroFattura
                    If c.DataDdt.HasValue Then wc.Cells(riga, 2).Value = c.DataDdt.Value
                    If c.ImportoFattura.HasValue Then wc.Cells(riga, 3).Value = c.ImportoFattura.Value
                    wc.Cells(riga, 4).Value = c.NumeroFile
                    wc.Cells(riga, 5).Value = c.RigheFile
                    If c.ImportoFile.HasValue Then wc.Cells(riga, 6).Value = c.ImportoFile.Value
                    If c.Differenza.HasValue Then wc.Cells(riga, 7).Value = c.Differenza.Value
                    wc.Cells(riga, 8).Value = c.Esito
                    If c.Esito <> EsitoOk Then
                        wc.Cells(riga, 1, riga, 8).Style.Fill.PatternType = ExcelFillStyle.Solid
                        wc.Cells(riga, 1, riga, 8).Style.Fill.BackgroundColor.SetColor(ColoreEsito(c.Esito))
                    End If
                Next
                riga += 1
                wc.Cells(riga, 1).Value = "TOTALE"
                wc.Cells(riga, 3).Formula = $"SUM(C{primaRiga}:C{riga - 1})"
                wc.Cells(riga, 6).Formula = $"SUM(F{primaRiga}:F{riga - 1})"
                wc.Cells(riga, 7).Formula = $"C{riga}-F{riga}"
                wc.Cells(riga, 1, riga, 8).Style.Font.Bold = True
                wc.Cells(riga, 1, riga, 8).Style.Border.Top.Style = ExcelBorderStyle.Thin
                wc.Cells(primaRiga, 2, riga, 2).Style.Numberformat.Format = "dd/mm/yyyy"
                wc.Cells(primaRiga, 3, riga, 3).Style.Numberformat.Format = "#,##0.00"
                wc.Cells(primaRiga, 6, riga, 7).Style.Numberformat.Format = "#,##0.00"
                wc.View.FreezePanes(primaRiga, 1)
                wc.Cells(wc.Dimension.Address).AutoFitColumns()
                wc.Select()
            End If

            package.SaveAs(New IO.FileInfo(percorso))
        End Using
    End Sub

    Public Function ColoreEsito(esito As String) As System.Drawing.Color
        Select Case esito
            Case EsitoOk : Return System.Drawing.Color.White
            Case EsitoDifferenza : Return System.Drawing.Color.MistyRose
            Case Else : Return System.Drawing.Color.LightYellow
        End Select
    End Function

    Private Function ScriviIntestazione(ws As ExcelWorksheet, t As TestataFattura, titolo As String) As Integer
        ws.Cells(1, 1).Value = titolo
        ws.Cells(1, 1).Style.Font.Bold = True
        ws.Cells(1, 1).Style.Font.Size = 14
        ws.Cells(2, 1).Value = $"{t.Fornitore} - fattura {t.NumeroFattura} del {t.DataFattura:dd/MM/yyyy} - totale documento {t.TotaleDocumento:N2}"
        ws.Cells(2, 1).Style.Font.Italic = True
        Return 4
    End Function

    Private Sub ScriviTitoli(ws As ExcelWorksheet, riga As Integer, titoli As String())
        For i As Integer = 0 To titoli.Length - 1
            With ws.Cells(riga, i + 1)
                .Value = titoli(i)
                .Style.Font.Bold = True
                .Style.Fill.PatternType = ExcelFillStyle.Solid
                .Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.FromArgb(210, 225, 245))
                .Style.Border.Bottom.Style = ExcelBorderStyle.Thin
            End With
        Next
    End Sub

End Module
