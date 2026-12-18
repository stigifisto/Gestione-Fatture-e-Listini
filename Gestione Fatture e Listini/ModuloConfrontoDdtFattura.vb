Imports System.Data.SqlClient
Imports System.Globalization
Imports System.Text.RegularExpressions
Imports ExcelDataReader
Imports OfficeOpenXml
Imports OfficeOpenXml.Style

''' <summary>
''' Lista dei DDT di una o più fatture elettroniche con il relativo importo, esportabile in Excel e
''' confrontabile con l'analoga lista fornita dal fornitore in un file Excel (anche con più fatture).
''' L'importo di un DDT è la somma delle righe collegate (Fatture_DDT.RiferimentoNumeroLinea =
''' Fatture_Righe.NumeroLinea). Se la fattura ha un solo DDT, le righe senza riferimento vanno a
''' quel DDT; altrimenti finiscono in "Righe senza DDT".
''' </summary>
Public Module ModuloConfrontoDdtFattura

    Public Const EtichettaSenzaDdt As String = "(righe senza DDT)"
    Private Const Tolleranza As Decimal = 0.01D

    Public Class DdtFattura
        ''' <summary>Fattura di appartenenza, es. "123430/V1 del 20/11/2026".</summary>
        Public Property Fattura As String = ""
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
        Public Property Fattura As String = ""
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

    ''' <summary>DDT di più fatture, ognuno con l'indicazione della fattura di appartenenza.</summary>
    Public Function CaricaDdtFatture(testate As List(Of TestataFattura)) As List(Of DdtFattura)
        Dim elenco As New List(Of DdtFattura)()
        For Each t In testate.OrderBy(Function(x) x.DataFattura).ThenBy(Function(x) x.NumeroFattura)
            For Each d In CaricaDdtFattura(t.IdFattura)
                d.Fattura = EtichettaFattura(t)
                elenco.Add(d)
            Next
        Next
        Return elenco
    End Function

    Public Function EtichettaFattura(t As TestataFattura) As String
        Return $"{t.NumeroFattura} del {t.DataFattura:dd/MM/yyyy}"
    End Function

    ''' <summary>Descrizione delle fatture per intestazioni e titoli.</summary>
    Public Function DescriviFatture(testate As List(Of TestataFattura)) As String
        Dim fornitori = String.Join(", ", testate.Select(Function(t) t.Fornitore).Distinct())
        Dim totale As Decimal = testate.Sum(Function(t) t.TotaleDocumento)
        If testate.Count = 1 Then
            Return $"{fornitori} — fattura {EtichettaFattura(testate(0))} — totale documento {totale:N2}"
        End If
        Return $"{fornitori} — {testate.Count} fatture ({String.Join(", ", testate.OrderBy(Function(t) t.DataFattura).Select(Function(t) t.NumeroFattura))}) — totale documenti {totale:N2}"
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
                .Fattura = ddt.Fattura, .NumeroFattura = ddt.Numero, .DataDdt = ddt.Data, .ImportoFattura = ddt.Importo(ivato)}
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

    ''' <summary>
    ''' Foglio "DDT fattura" con tutti i DDT e, se c'è un confronto, foglio "Confronto" con le righe
    ''' passate (quelle degli esiti mostrati a video). La colonna Fattura c'è solo con più fatture.
    ''' </summary>
    Public Sub EsportaExcel(percorso As String, testate As List(Of TestataFattura), ddt As List(Of DdtFattura),
                            confronto As List(Of RigaConfronto), descrizioneConfronto As String)
        Dim conFattura As Boolean = testate.Count > 1
        Dim k As Integer = If(conFattura, 1, 0)       ' scostamento delle colonne
        Dim L = Function(col As Integer) LetteraColonna(col - 1)

        Using package As New ExcelPackage()
            Dim ws = package.Workbook.Worksheets.Add("DDT fattura")
            Dim riga As Integer = ScriviIntestazione(ws, testate, If(conFattura, "Elenco DDT delle fatture", "Elenco DDT della fattura"))

            ScriviTitoli(ws, riga, If(conFattura, {"Fattura"}, {}).Concat(
                         {"Numero DDT", "Data DDT", "Righe", "Imponibile", "Totale IVA inclusa", "Note"}).ToArray())
            Dim primaRiga As Integer = riga + 1
            For Each d In ddt
                riga += 1
                If conFattura Then ws.Cells(riga, 1).Value = d.Fattura
                ws.Cells(riga, 1 + k).Value = d.Numero
                If d.Data.HasValue Then ws.Cells(riga, 2 + k).Value = d.Data.Value
                ws.Cells(riga, 3 + k).Value = d.Righe
                If d.Imponibile.HasValue Then ws.Cells(riga, 4 + k).Value = d.Imponibile.Value
                If d.TotaleIvato.HasValue Then ws.Cells(riga, 5 + k).Value = d.TotaleIvato.Value
                ws.Cells(riga, 6 + k).Value = d.Nota
            Next
            riga += 1
            ws.Cells(riga, 1).Value = "TOTALE"
            For Each col In {3 + k, 4 + k, 5 + k}
                ws.Cells(riga, col).Formula = $"SUM({L(col)}{primaRiga}:{L(col)}{riga - 1})"
            Next
            ws.Cells(riga, 1, riga, 6 + k).Style.Font.Bold = True
            ws.Cells(riga, 1, riga, 6 + k).Style.Border.Top.Style = ExcelBorderStyle.Thin
            ws.Cells(primaRiga, 2 + k, riga, 2 + k).Style.Numberformat.Format = "dd/mm/yyyy"
            ws.Cells(primaRiga, 4 + k, riga, 5 + k).Style.Numberformat.Format = "#,##0.00"
            ws.View.FreezePanes(primaRiga, 1)
            ws.Cells(ws.Dimension.Address).AutoFitColumns()

            If confronto IsNot Nothing Then
                Dim wc = package.Workbook.Worksheets.Add("Confronto")
                riga = ScriviIntestazione(wc, testate, "Confronto con il file del fornitore: " & descrizioneConfronto)
                ScriviTitoli(wc, riga, If(conFattura, {"Fattura"}, {}).Concat(
                             {"DDT fattura", "Data DDT", "Importo fattura", "DDT file fornitore", "Righe file", "Importo file", "Differenza", "Esito"}).ToArray())
                primaRiga = riga + 1
                For Each c In confronto
                    riga += 1
                    If conFattura Then wc.Cells(riga, 1).Value = c.Fattura
                    wc.Cells(riga, 1 + k).Value = c.NumeroFattura
                    If c.DataDdt.HasValue Then wc.Cells(riga, 2 + k).Value = c.DataDdt.Value
                    If c.ImportoFattura.HasValue Then wc.Cells(riga, 3 + k).Value = c.ImportoFattura.Value
                    wc.Cells(riga, 4 + k).Value = c.NumeroFile
                    wc.Cells(riga, 5 + k).Value = c.RigheFile
                    If c.ImportoFile.HasValue Then wc.Cells(riga, 6 + k).Value = c.ImportoFile.Value
                    If c.Differenza.HasValue Then wc.Cells(riga, 7 + k).Value = c.Differenza.Value
                    wc.Cells(riga, 8 + k).Value = c.Esito
                    If c.Esito <> EsitoOk Then
                        wc.Cells(riga, 1, riga, 8 + k).Style.Fill.PatternType = ExcelFillStyle.Solid
                        wc.Cells(riga, 1, riga, 8 + k).Style.Fill.BackgroundColor.SetColor(ColoreEsito(c.Esito))
                    End If
                Next
                riga += 1
                wc.Cells(riga, 1).Value = "TOTALE"
                wc.Cells(riga, 3 + k).Formula = $"SUM({L(3 + k)}{primaRiga}:{L(3 + k)}{riga - 1})"
                wc.Cells(riga, 6 + k).Formula = $"SUM({L(6 + k)}{primaRiga}:{L(6 + k)}{riga - 1})"
                wc.Cells(riga, 7 + k).Formula = $"{L(3 + k)}{riga}-{L(6 + k)}{riga}"
                wc.Cells(riga, 1, riga, 8 + k).Style.Font.Bold = True
                wc.Cells(riga, 1, riga, 8 + k).Style.Border.Top.Style = ExcelBorderStyle.Thin
                wc.Cells(primaRiga, 2 + k, riga, 2 + k).Style.Numberformat.Format = "dd/mm/yyyy"
                wc.Cells(primaRiga, 3 + k, riga, 3 + k).Style.Numberformat.Format = "#,##0.00"
                wc.Cells(primaRiga, 6 + k, riga, 7 + k).Style.Numberformat.Format = "#,##0.00"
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

    Private Function ScriviIntestazione(ws As ExcelWorksheet, testate As List(Of TestataFattura), titolo As String) As Integer
        ws.Cells(1, 1).Value = titolo
        ws.Cells(1, 1).Style.Font.Bold = True
        ws.Cells(1, 1).Style.Font.Size = 14
        ws.Cells(2, 1).Value = DescriviFatture(testate)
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
