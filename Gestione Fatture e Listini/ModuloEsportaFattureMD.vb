Imports System.Data.SqlClient
Imports System.Globalization
Imports System.Text
Imports System.Text.RegularExpressions

''' <summary>
''' Esportazione delle fatture del fornitore MD in un file di testo a tracciato fisso (137 caratteri)
''' per l'acquisizione in contabilità. Tracciato: c:\testpdf\TRACCIATO FILE FORNITORI.xlsx
''' </summary>
Public Module ModuloEsportaFattureMD

    Public Const LunghezzaRecordMD As Integer = 137

    Private ReadOnly RegexRifDoc As New Regex("Rif\.Doc\.\s*(?<num>\S+?)\s*-\s*del\s+(?<data>\d{2}/\d{2}/\d{4})",
                                              RegexOptions.IgnoreCase)

    ''' <summary>
    ''' Legge le righe delle fatture MD (causale "FATTURA | - PDC:") filtrate per data fattura
    ''' o per data importazione e aggiunge le colonne calcolate del tracciato.
    ''' </summary>
    Public Function CaricaRigheFattureMD(dal As Date, al As Date, perDataImportazione As Boolean) As DataTable
        Dim filtroData As String = If(perDataImportazione,
            "t.DataImportazione >= @Dal AND t.DataImportazione < DATEADD(DAY, 1, @Al)",
            "t.DataFattura BETWEEN @Dal AND @Al")

        Dim sql As String =
            "SELECT t.ID_Fattura, t.NumeroFattura, t.DataFattura, t.TipoDocumento, t.Causale, " &
            "       d.NumeroDDT, d.DataDDT, d.RiferimentoNumeroLinea, r.NumeroLinea, r.CodiceArticolo, " &
            "       r.Quantita, r.PrezzoUnitario, t.ImportoTotaleDocumento, r.UnitaMisura, " &
            "       SUBSTRING(t.Causale, 18, 6) AS CodiceMD, m.MAGGRD " &
            "FROM Fatture_Testate t " &
            "JOIN Fatture_Righe r ON r.ID_Fattura = t.ID_Fattura " &
            "OUTER APPLY (SELECT TOP 1 dd.NumeroDDT, dd.DataDDT, dd.RiferimentoNumeroLinea " &
            "             FROM Fatture_DDT dd " &
            "             WHERE dd.ID_Fattura = t.ID_Fattura " &
            "               AND (dd.RiferimentoNumeroLinea = r.NumeroLinea OR dd.RiferimentoNumeroLinea IS NULL) " &
            "             ORDER BY CASE WHEN dd.RiferimentoNumeroLinea = r.NumeroLinea THEN 0 ELSE 1 END, dd.ID_DDT) d " &
            "OUTER APPLY (SELECT TOP 1 tm.MAGGRD FROM TRASCODIFICAMD tm " &
            "             WHERE tm.CODICEMD = SUBSTRING(t.Causale, 18, 6)) m " &
            "WHERE t.CedenteDenominazione LIKE '%MD%' " &
            "  AND t.Causale LIKE '%FATTURA | - PDC:%' " &
            "  AND " & filtroData & " " &
            "ORDER BY t.DataFattura, t.NumeroFattura, r.NumeroLinea"

        Dim dt As New DataTable()
        Using conn As New SqlConnection(ModuloImportFattureXml.connectionString)
            Using cmd As New SqlCommand(sql, conn)
                cmd.CommandTimeout = 300
                cmd.Parameters.Add("@Dal", SqlDbType.DateTime).Value = dal.Date
                cmd.Parameters.Add("@Al", SqlDbType.DateTime).Value = al.Date
                Using da As New SqlDataAdapter(cmd)
                    da.Fill(dt)
                End Using
            End Using
        End Using

        dt.Columns.Add("Magazzino", GetType(String))
        dt.Columns.Add("UM", GetType(String))
        dt.Columns.Add("NumeroBolla", GetType(String))
        dt.Columns.Add("DataBolla", GetType(String))
        dt.Columns.Add("Anomalia", GetType(String))
        dt.Columns.Add("Record", GetType(String))

        For Each row As DataRow In dt.Rows
            CompletaRiga(row)
        Next

        Return dt
    End Function

    Private Sub CompletaRiga(row As DataRow)
        Dim anomalie As New List(Of String)

        ' Magazzino da TRASCODIFICAMD
        Dim magazzino As String = If(IsDBNull(row("MAGGRD")), "", row("MAGGRD").ToString().Trim())
        If magazzino = "" Then anomalie.Add("Magazzino non trovato per codice MD " & row("CodiceMD").ToString())
        row("Magazzino") = magazzino

        ' Unità di misura: PZ diventa NR
        Dim um As String = If(IsDBNull(row("UnitaMisura")), "", row("UnitaMisura").ToString().Trim().ToUpper())
        If um = "PZ" Then um = "NR"
        row("UM") = um

        ' Bolla: dal DDT della riga, altrimenti dalla causale dopo "Rif.Doc."
        Dim numeroBolla As String = If(IsDBNull(row("NumeroDDT")), "", row("NumeroDDT").ToString().Trim())
        Dim dataBolla As Date? = If(IsDBNull(row("DataDDT")), CType(Nothing, Date?), CDate(row("DataDDT")))
        If numeroBolla = "" OrElse Not dataBolla.HasValue Then
            Dim m As Match = RegexRifDoc.Match(row("Causale").ToString())
            If m.Success Then
                If numeroBolla = "" Then numeroBolla = m.Groups("num").Value
                If Not dataBolla.HasValue Then
                    dataBolla = Date.ParseExact(m.Groups("data").Value, "dd/MM/yyyy", CultureInfo.InvariantCulture)
                End If
            End If
        End If
        If numeroBolla = "" Then anomalie.Add("Numero bolla non trovato")
        If Not dataBolla.HasValue Then anomalie.Add("Data bolla non trovata")
        row("NumeroBolla") = numeroBolla
        row("DataBolla") = If(dataBolla.HasValue, dataBolla.Value.ToString("dd-MM-yyyy"), "")

        Dim codice As String = If(IsDBNull(row("CodiceArticolo")), "", row("CodiceArticolo").ToString().Trim())
        If codice = "" Then anomalie.Add("Codice articolo mancante")
        If codice.Length > 8 Then anomalie.Add("Codice articolo più lungo di 8 caratteri")

        Try
            row("Record") = ComponiRecordMD(row)
        Catch ex As OverflowException
            anomalie.Add(ex.Message)
            row("Record") = ""
        End Try

        row("Anomalia") = String.Join("; ", anomalie)
    End Sub

    ''' <summary>Compone il record a tracciato fisso di 137 caratteri per una riga di fattura.</summary>
    Public Function ComponiRecordMD(row As DataRow) As String
        Dim sb As New StringBuilder(LunghezzaRecordMD)
        sb.Append("00000999")                                                           ' 1   FORNITORE
        sb.Append("000")                                                                ' 9   FILIALE
        sb.Append(AllineaDestraZeri(row("Magazzino").ToString(), 3))                     ' 12  MAGAZZINO
        sb.Append(AllineaSinistraSpazi(ValoreTesto(row("CodiceArticolo")), 8))           ' 15  CODICE ARTICOLO
        sb.Append(AllineaSinistraSpazi(row("UM").ToString(), 2))                         ' 23  UNITA DI MISURA
        sb.Append(FormattaNumero(ValoreDecimale(row("Quantita")), 9, 2, "Quantità"))    ' 25  QUANTITA
        sb.Append(FormattaNumero(ValoreDecimale(row("PrezzoUnitario")), 15, 4, "Prezzo")) ' 34 PREZZO
        sb.Append("00000")                                                              ' 49  SCONTO 1
        sb.Append("00000")                                                              ' 54  SCONTO 2
        sb.Append("00000")                                                              ' 59  SCONTO 3
        sb.Append("00000")                                                              ' 64  SCONTO 4
        sb.Append("EUR ")                                                               ' 69  VALUTA
        sb.Append("0000")                                                               ' 73  SERIE BOLLA
        sb.Append(AllineaDestraZeri(row("NumeroBolla").ToString(), 9))                   ' 77  NUMERO BOLLA
        sb.Append(AllineaSinistraSpazi(row("DataBolla").ToString(), 10))                 ' 86  DATA BOLLA
        sb.Append("0000")                                                               ' 96  SERIE FATTURA
        sb.Append(AllineaDestraZeri(ValoreTesto(row("NumeroFattura")), 9))               ' 100 NUMERO FATTURA
        sb.Append(CDate(row("DataFattura")).ToString("dd-MM-yyyy"))                     ' 109 DATA FATTURA
        sb.Append(FormattaNumero(ValoreDecimale(row("ImportoTotaleDocumento")), 15, 4, "Importo fattura")) ' 119 IMPORTO
        sb.Append("131")                                                                ' 134 CONDIZIONE PAGAMENTO
        sb.Append(" ")                                                                  ' 137 FLAG PROCESSATO

        If sb.Length <> LunghezzaRecordMD Then
            Throw New InvalidOperationException($"Record di lunghezza {sb.Length} invece di {LunghezzaRecordMD}")
        End If
        Return sb.ToString()
    End Function

    ''' <summary>
    ''' Numero con decimali impliciti, allineato a destra con zeri. Se negativo il primo carattere è "-".
    ''' Es. 10,45 su 9 con 2 decimali = 000001045; -4,5 su 15 con 4 decimali = -00000000045000.
    ''' </summary>
    Public Function FormattaNumero(valore As Decimal, lunghezza As Integer, decimali As Integer, nomeCampo As String) As String
        Dim scalato As Decimal = Math.Round(Math.Abs(valore) * CDec(Math.Pow(10, decimali)), 0, MidpointRounding.AwayFromZero)
        Dim cifre As String = scalato.ToString("0", CultureInfo.InvariantCulture)
        Dim negativo As Boolean = valore < 0 AndAlso scalato <> 0
        Dim spazio As Integer = If(negativo, lunghezza - 1, lunghezza)
        If cifre.Length > spazio Then
            Throw New OverflowException($"{nomeCampo} {valore} non sta in {lunghezza} caratteri")
        End If
        Return If(negativo, "-", "") & cifre.PadLeft(spazio, "0"c)
    End Function

    ''' <summary>Prende gli ultimi N caratteri e allinea a destra con zeri.</summary>
    Public Function AllineaDestraZeri(valore As String, lunghezza As Integer) As String
        Dim v As String = If(valore, "").Trim()
        If v.Length > lunghezza Then v = v.Substring(v.Length - lunghezza)
        Return v.PadLeft(lunghezza, "0"c)
    End Function

    ''' <summary>Allinea a sinistra con spazi, troncando se più lungo.</summary>
    Public Function AllineaSinistraSpazi(valore As String, lunghezza As Integer) As String
        Dim v As String = If(valore, "").Trim()
        If v.Length > lunghezza Then v = v.Substring(0, lunghezza)
        Return v.PadRight(lunghezza, " "c)
    End Function

    Private Function ValoreTesto(v As Object) As String
        Return If(IsDBNull(v) OrElse v Is Nothing, "", v.ToString())
    End Function

    Private Function ValoreDecimale(v As Object) As Decimal
        Return If(IsDBNull(v) OrElse v Is Nothing, 0D, Convert.ToDecimal(v))
    End Function

    ''' <summary>Scrive il file di testo (ANSI, righe separate da CRLF) con i record validi.</summary>
    Public Function ScriviFileMD(dt As DataTable, percorso As String, includiAnomalie As Boolean) As Integer
        Dim scritte As Integer = 0
        Using sw As New IO.StreamWriter(percorso, False, Encoding.Default)
            sw.NewLine = vbCrLf
            For Each row As DataRow In dt.Rows
                Dim record As String = row("Record").ToString()
                If Not includiAnomalie AndAlso row("Anomalia").ToString() <> "" Then Continue For
                If record.Length = LunghezzaRecordMD Then
                    sw.WriteLine(record)
                    scritte += 1
                End If
            Next
        End Using
        Return scritte
    End Function

End Module
