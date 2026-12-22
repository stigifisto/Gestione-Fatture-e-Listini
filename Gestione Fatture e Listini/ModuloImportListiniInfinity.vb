Imports System.Data.OleDb
Imports System.Data.SqlClient

''' <summary>
''' Logica di import listini AS400/Infinity e fatture AS400, estratta da frmAnomalie.vb
''' della soluzione "Importazione Fatture Elettroniche" (invariata nel corpo/SQL) per essere
''' riutilizzabile da frmConsolidamentoDati senza dipendere da un'istanza di quel form.
''' </summary>
Module ModuloImportListiniInfinity
    Public Const connectionString As String = "Server=192.168.2.19\inalcasql12;Database=infinitydb;User ID=infinity_UTENTE;Password=antonio.speziali"

    Public Function GetListinoDaAS400(dataInizio As Date) As DataTable
        Dim as400ConnString As String = "Provider=IBMDA400;Data Source=192.168.2.200;User Id=EDPUSER;Password=EDPUSER;"
        Dim dtListino As New DataTable()

        Using conn As New OleDbConnection(as400ConnString)
            Try
                conn.Open()
            Catch ex As OleDbException
                For i As Integer = 0 To ex.Errors.Count - 1
                    Console.WriteLine("Index #" & i.ToString() & ControlChars.CrLf &
                          "Message: " & ex.Errors(i).Message & ControlChars.CrLf &
                          "Native: " & ex.Errors(i).NativeError.ToString() & ControlChars.CrLf &
                          "Source: " & ex.Errors(i).Source & ControlChars.CrLf &
                          "SQL: " & ex.Errors(i).SQLState & ControlChars.CrLf)
                Next
            End Try

            Dim sql As String = "SELECT COFCOF AS CodiceArticoloFornitore, " &
                                "COFCOD AS CodiceArticolo, " &
                                "COFDEF AS DescrizioneArticolo, " &
                                "LIAPRZ AS PrezzoLordo, " &
                                "LIASC1 as Sconto1, LIASC2 as Sconto2, LIASC3 as Sconto3, LIASC4 as Sconto4, " &
                                "LIADAI AS DataInizioValidita, " &
                                "SOGPARTIVA AS PartitaIVAFornitore,  " &
                                "LIAFOR as Fornitore, " &
                                "CONCAT(LIALIS,LIAVAL) as ValidoPer, " &
                                "substring( ATBUNI , 1, 20) as DescrizioneListino " &
                                "FROM inadati.oalia01l left join inadati.anfrn03l on liasoc=frnsocieta and liafor=frnksc left join " &
                                "pjgruppo.ansog01l on frnsogg=sogsogg left join inadati.oacof01l on liasoc=cofsoc and liacod=cofcod and liafor=coffor left join pjgruppo.anatb00f " &
                                "on atbazi=liasoc and CONCAT(LIALIS,LIAVAL)=substring( ATBKEY, 10, 5) and atbcod='F01' " &
                                $" where liasoc='GRD' and LIALIS NOT LIKE 'P%' and liaval='EUR ' And frnfiliale='0'  And liadai>='{dataInizio:yyyy-MM-dd}'" &
                                " and COFCOF is not null ORDER BY LIALIS, LIAFOR, COFCOF, LIADAI        "
            Using cmd As New OleDbCommand(sql, conn)
                Using reader As OleDbDataReader = cmd.ExecuteReader(CommandBehavior.SequentialAccess)
                    dtListino.Load(reader)
                End Using
            End Using
        End Using

        ' 2. Aggiungiamo la colonna DataFineValidita che l'AS400 non ha
        dtListino.Columns.Add("DataFineValidita", GetType(DateTime))

        ' 3. Ciclo per calcolare la data fine (logica discussa prima)
        For i As Integer = 0 To dtListino.Rows.Count - 1
            Application.DoEvents()
            Dim rigaCorrente = dtListino.Rows(i)

            If i < dtListino.Rows.Count - 1 Then
                Dim rigaSuccessiva = dtListino.Rows(i + 1)

                ' Se è lo stesso articolo, la fine è l'inizio del prossimo -1 giorno
                If rigaCorrente("CodiceArticoloFornitore").ToString() = rigaSuccessiva("CodiceArticoloFornitore").ToString() Then
                    Dim inizioSucc = Convert.ToDateTime(rigaSuccessiva("DataInizioValidita"))
                    rigaCorrente("DataFineValidita") = inizioSucc.AddDays(-1)
                Else
                    ' Ultimo prezzo di questo articolo
                    rigaCorrente("DataFineValidita") = New DateTime(2099, 12, 31)
                End If
            Else
                ' Ultima riga in assoluto del DataTable
                rigaCorrente("DataFineValidita") = New DateTime(2099, 12, 31)
            End If
        Next

        Return dtListino
    End Function

    Public Sub SalvaListinoSuSQL(dt As DataTable, dataInizio As Date, Optional progress As IProgress(Of Integer) = Nothing)
        Dim sqlDelete As String = "DELETE FROM Listini_Acquisto_As400 WHERE DataInizioValidita >= @dataInizio"
        Dim sqlInsert As String = "INSERT INTO Listini_Acquisto_As400 (" &
        "CodiceFornitore, ID_FiscaleIVA_Fornitore, CodiceArticolo, DescrizioneArticolo, " &
        "PrezzoLordo, Sconto1, Sconto2, Sconto3, Sconto4, DataInizioValidita, DataFineValidita, ValidoPer, DescrizioneListino) " &
        "VALUES (@codfor, @piva, @cdart, @desc, @prezzo, @s1, @s2, @s3, @s4, @inizio, @fine, @valper, @desclis)"
        Using conn As New SqlConnection(connectionString)
            conn.Open()
            Using trans = conn.BeginTransaction()
                Try
                    Using cmdDel As New SqlCommand(sqlDelete, conn, trans)
                        cmdDel.Parameters.AddWithValue("@dataInizio", dataInizio)
                        cmdDel.ExecuteNonQuery()
                    End Using

                    For i As Integer = 0 To dt.Rows.Count - 1
                        Dim row As DataRow = dt.Rows(i)

                        Using cmd As New SqlCommand(sqlInsert, conn, trans)
                            cmd.Parameters.AddWithValue("@codfor", row("Fornitore"))
                            cmd.Parameters.AddWithValue("@piva", row("PartitaIVAFornitore"))
                            cmd.Parameters.AddWithValue("@cdart", row("CodiceArticolo"))
                            cmd.Parameters.AddWithValue("@desc", row("DescrizioneArticolo"))
                            cmd.Parameters.AddWithValue("@prezzo", row("PrezzoLordo"))
                            cmd.Parameters.AddWithValue("@s1", If(IsDBNull(row("Sconto1")), 0, row("Sconto1")))
                            cmd.Parameters.AddWithValue("@s2", If(IsDBNull(row("Sconto2")), 0, row("Sconto2")))
                            cmd.Parameters.AddWithValue("@s3", If(IsDBNull(row("Sconto3")), 0, row("Sconto3")))
                            cmd.Parameters.AddWithValue("@s4", If(IsDBNull(row("Sconto4")), 0, row("Sconto4")))
                            cmd.Parameters.AddWithValue("@inizio", row("DataInizioValidita"))
                            cmd.Parameters.AddWithValue("@fine", row("DataFineValidita"))
                            cmd.Parameters.AddWithValue("@valper", row("ValidoPer"))
                            cmd.Parameters.AddWithValue("@desclis", row("DescrizioneListino"))
                            cmd.ExecuteNonQuery()
                        End Using

                        If i Mod 100 = 99 Then progress?.Report(i + 1)
                    Next

                    RicalcolaFineListiniAs400(conn, trans)

                    trans.Commit()
                    progress?.Report(dt.Rows.Count)
                Catch ex As Exception
                    trans.Rollback()
                    Throw
                End Try
            End Using
        End Using
    End Sub

    ''' <summary>
    ''' Ricalcola la data fine su tutta Listini_Acquisto_As400: ogni prezzo termina il giorno prima
    ''' del successivo (stesso fornitore, articolo e ValidoPer), l'ultimo resta aperto al 31/12/2099.
    ''' Serve dopo l'import (che legge da AS400 solo i prezzi da una data in poi, lasciando aperto
    ''' l'ultimo prezzo precedente) e dopo l'eliminazione di un'importazione.
    ''' </summary>
    Public Sub RicalcolaFineListiniAs400(conn As SqlConnection, trans As SqlTransaction)
        Const sql As String = "
            ;WITH x AS (
                SELECT DataFineValidita,
                       ISNULL(DATEADD(DAY, -1, LEAD(DataInizioValidita) OVER (
                           PARTITION BY CodiceFornitore, CodiceArticolo, ValidoPer
                           ORDER BY DataInizioValidita)), '20991231') AS NuovaFine
                FROM Listini_Acquisto_As400
            )
            UPDATE x SET DataFineValidita = NuovaFine
            WHERE DataFineValidita IS NULL OR DataFineValidita <> NuovaFine"
        Using cmd As New SqlCommand(sql, conn, trans)
            cmd.CommandTimeout = 300
            cmd.ExecuteNonQuery()
        End Using
    End Sub

    Public Function GetFattureDaAS400(dataInizio As Date) As DataTable
        Dim as400ConnString As String = "Provider=IBMDA400;Data Source=192.168.2.200;User Id=EDPUSER;Password=EDPUSER;"
        Dim dtFatture As New DataTable()

        Using conn As New OleDbConnection(as400ConnString)
            Try
                conn.Open()
            Catch ex As OleDbException
                For i As Integer = 0 To ex.Errors.Count - 1
                    Console.WriteLine("Index #" & i.ToString() & ControlChars.CrLf &
                          "Message: " & ex.Errors(i).Message & ControlChars.CrLf &
                          "Native: " & ex.Errors(i).NativeError.ToString() & ControlChars.CrLf &
                          "Source: " & ex.Errors(i).Source & ControlChars.CrLf &
                          "SQL: " & ex.Errors(i).SQLState & ControlChars.CrLf)
                Next
            End Try

            ' Codice articolo del fornitore da OACOF04L (moasoc=cofsoc, moafor=coffor, moacod=cofcod).
            ' Per alcuni articoli lo stesso fornitore ha più codici: se ne tiene uno solo (il minore),
            ' altrimenti la join duplicherebbe le righe fattura.
            Dim sql As String = "SELECT DISTINCT MOAFOR, MOACOD, COFCOF, MOADES, MOAQTA, MOAPRZ, " &
                                "MOAVAV, MOASC1, MOASC2, MOASC3, MOASC4, MOACDC, entdescr, MOADBO, " &
                                "MOANBO, MOADFT, MOANFT " &
                                "FROM inadati.oamoa06l " &
                                "left join inadati.anent02l on moasoc = entsocieta and ENTTPRIFAN ='CDC' and moacdc = ententita " &
                                "left join (SELECT COFSOC, COFFOR, COFCOD, MIN(COFCOF) AS COFCOF FROM inadati.oacof04l " &
                                "WHERE COFCOF <> ' ' GROUP BY COFSOC, COFFOR, COFCOD) cof " &
                                "on moasoc = cof.cofsoc and moafor = cof.coffor and moacod = cof.cofcod " &
                                $"WHERE moasoc = 'GRD' and moadbo >= '{dataInizio:yyyy-MM-dd}' " &
                                "AND MOACOD BETWEEN '000001' AND '999999' " &
                                "ORDER BY moafor, moadbo, moanbo, moacod"

            Using cmd As New OleDbCommand(sql, conn)
                Using reader As OleDbDataReader = cmd.ExecuteReader(CommandBehavior.SequentialAccess)
                    dtFatture.Load(reader)
                End Using
            End Using
        End Using

        Return dtFatture
    End Function

    ''' <summary>
    ''' Sostituisce su Fatture_AS400 le righe con data bolla dal giorno indicato: cancella e
    ''' reinserisce in un'unica transazione, scrivendo le righe tutte insieme con SqlBulkCopy
    ''' (inserite una alla volta si andava a circa 900 righe al minuto).
    ''' </summary>
    Public Sub SalvaFattureAS400SuSQL(dt As DataTable, dataInizio As Date, Optional progress As IProgress(Of Integer) = Nothing)
        ' Righe nel formato della tabella SQL, con le stesse regole del vecchio inserimento riga per
        ' riga: sconti nulli a 0, codice articolo fornitore vuoto a NULL.
        Dim righe As New DataTable()
        righe.Columns.Add("MOAFOR", GetType(String))
        righe.Columns.Add("MOACOD", GetType(String))
        righe.Columns.Add("COFCOF", GetType(String))
        righe.Columns.Add("MOADES", GetType(String))
        For Each nome As String In {"MOAQTA", "MOAPRZ", "MOAVAV", "MOASC1", "MOASC2", "MOASC3", "MOASC4"}
            righe.Columns.Add(nome, GetType(Decimal))
        Next
        righe.Columns.Add("MOACDC", GetType(String))
        righe.Columns.Add("ENTDESCR", GetType(String))
        righe.Columns.Add("MOADBO", GetType(Date))
        righe.Columns.Add("MOANBO", GetType(Integer))
        righe.Columns.Add("MOADFT", GetType(Date))
        righe.Columns.Add("MOANFT", GetType(Integer))

        Dim haCofcof As Boolean = dt.Columns.Contains("COFCOF")
        For Each row As DataRow In dt.Rows
            Dim cof As String = If(haCofcof AndAlso Not IsDBNull(row("COFCOF")), row("COFCOF").ToString().Trim(), "")
            righe.Rows.Add(
                row("MOAFOR"), row("MOACOD"), If(cof = "", DBNull.Value, CObj(cof)), row("MOADES"),
                ValoreDecimale(row("MOAQTA"), DBNull.Value), ValoreDecimale(row("MOAPRZ"), DBNull.Value), ValoreDecimale(row("MOAVAV"), DBNull.Value),
                ValoreDecimale(row("MOASC1"), 0D), ValoreDecimale(row("MOASC2"), 0D), ValoreDecimale(row("MOASC3"), 0D), ValoreDecimale(row("MOASC4"), 0D),
                row("MOACDC"), row("entdescr"),
                ValoreData(row("MOADBO")), ValoreIntero(row("MOANBO")), ValoreData(row("MOADFT")), ValoreIntero(row("MOANFT")))
        Next

        Using conn As New SqlConnection(connectionString)
            conn.Open()
            Using trans = conn.BeginTransaction()
                Try
                    Using cmdDel As New SqlCommand("DELETE FROM Fatture_AS400 WHERE MOADBO >= @dataInizio", conn, trans)
                        cmdDel.CommandTimeout = 600
                        cmdDel.Parameters.AddWithValue("@dataInizio", dataInizio)
                        cmdDel.ExecuteNonQuery()
                    End Using

                    Using bulk As New SqlBulkCopy(conn, SqlBulkCopyOptions.Default, trans)
                        bulk.DestinationTableName = "dbo.Fatture_AS400"
                        bulk.BulkCopyTimeout = 600
                        bulk.BatchSize = 5000
                        For Each col As DataColumn In righe.Columns
                            bulk.ColumnMappings.Add(col.ColumnName, col.ColumnName)
                        Next
                        If progress IsNot Nothing Then
                            bulk.NotifyAfter = 1000
                            AddHandler bulk.SqlRowsCopied, Sub(sender, e) progress.Report(CInt(e.RowsCopied))
                        End If
                        bulk.WriteToServer(righe)
                    End Using

                    trans.Commit()
                    progress?.Report(dt.Rows.Count)
                Catch ex As Exception
                    trans.Rollback()
                    Throw
                End Try
            End Using
        End Using
    End Sub

    Private Function ValoreDecimale(v As Object, seNullo As Object) As Object
        Return If(IsDBNull(v), seNullo, CObj(Convert.ToDecimal(v)))
    End Function

    Private Function ValoreData(v As Object) As Object
        Return If(IsDBNull(v), DBNull.Value, CObj(Convert.ToDateTime(v)))
    End Function

    Private Function ValoreIntero(v As Object) As Object
        Return If(IsDBNull(v), DBNull.Value, CObj(Convert.ToInt32(v)))
    End Function

    Public Const FornitoreInalcaAs400 As String = "00007003"
    Private Const ClienteInalcaOrdtes As String = "23649"

    ''' <summary>
    ''' Da eseguire dopo SalvaFattureAS400SuSQL: per le fatture Inalca scrive in Fatture_AS400.LIALIS il
    ''' listino (TLIST) dell'ordine in ULTROCCHI.ORDTES (cliente 23649), cercato per numero fattura
    ''' (NUFAT = MOANFT) e data fattura (DAFFA = MOADFT in formato AAAAMMGG). Una fattura può
    ''' raggruppare bolle con listini diversi (es. GM e 71): si usa prima il listino della bolla
    ''' (TBOLL/TDTBO = MOANBO/MOADBO) e, se la bolla non si trova, quello più frequente della fattura.
    ''' Aggiorna le righe importate da dataInizio e quelle precedenti ancora senza listino.
    ''' Restituisce le righe aggiornate e quelle rimaste senza listino.
    ''' </summary>
    Public Function AggiornaListinoFattureInalca(dataInizio As Date) As (Aggiornate As Integer, SenzaListino As Integer)
        Const ambito As String = "f.MOAFOR = @for AND (f.MOADBO >= @dataInizio OR f.LIALIS IS NULL)"

        Using conn As New SqlConnection(connectionString)
            conn.Open()

            Dim primaFattura As Object
            Using cmd As New SqlCommand("SELECT MIN(f.MOADFT) FROM Fatture_AS400 f WHERE " & ambito, conn)
                cmd.Parameters.AddWithValue("@for", FornitoreInalcaAs400)
                cmd.Parameters.AddWithValue("@dataInizio", dataInizio)
                primaFattura = cmd.ExecuteScalar()
            End Using
            If primaFattura Is Nothing OrElse primaFattura Is DBNull.Value Then Return (0, 0)

            ' Ordini fatturati del cliente Inalca su AS400 dalla prima data fattura da aggiornare
            Dim ordini As New DataTable()
            ordini.Columns.Add("NUFAT", GetType(Integer))
            ordini.Columns.Add("DAFFA", GetType(Date))
            ordini.Columns.Add("TBOLL", GetType(Integer))
            ordini.Columns.Add("TDTBO", GetType(Date))
            ordini.Columns.Add("TLIST", GetType(String))
            Dim as400ConnString As String = "Provider=IBMDA400;Data Source=192.168.2.200;User Id=EDPUSER;Password=EDPUSER;"
            Using connAs400 As New OleDbConnection(as400ConnString)
                connAs400.Open()
                Dim sql As String = "SELECT NUFAT, DAFFA, TBOLL, TDTBO, TLIST FROM ULTROCCHI.ORDTES " &
                                    $"WHERE CDCLI = '{ClienteInalcaOrdtes}' AND NUFAT <> 0 AND TLIST <> ' ' " &
                                    $"AND DAFFA >= {CDate(primaFattura):yyyyMMdd} " &
                                    "GROUP BY NUFAT, DAFFA, TBOLL, TDTBO, TLIST" ' raggruppare su AS400 è molto più veloce che leggere riga per riga
                Using cmd As New OleDbCommand(sql, connAs400)
                    Using rd As OleDbDataReader = cmd.ExecuteReader()
                        While rd.Read()
                            Dim daffa As Date, tdtbo As Date
                            If Not Date.TryParseExact(rd("DAFFA").ToString(), "yyyyMMdd", Globalization.CultureInfo.InvariantCulture,
                                                      Globalization.DateTimeStyles.None, daffa) Then Continue While
                            Dim dataBolla As Object = DBNull.Value
                            If Date.TryParseExact(rd("TDTBO").ToString(), "yyyyMMdd", Globalization.CultureInfo.InvariantCulture,
                                                  Globalization.DateTimeStyles.None, tdtbo) Then dataBolla = tdtbo
                            ordini.Rows.Add(Convert.ToInt32(rd("NUFAT")), daffa, Convert.ToInt32(rd("TBOLL")), dataBolla, rd("TLIST").ToString().Trim())
                        End While
                    End Using
                End Using
            End Using

            Using trans = conn.BeginTransaction()
                Try
                    Using cmd As New SqlCommand("CREATE TABLE #Ordtes (NUFAT int, DAFFA datetime, TBOLL int, TDTBO datetime NULL, TLIST varchar(2))", conn, trans)
                        cmd.ExecuteNonQuery()
                    End Using
                    Using bulk As New SqlBulkCopy(conn, SqlBulkCopyOptions.Default, trans) With {.DestinationTableName = "#Ordtes"}
                        bulk.WriteToServer(ordini)
                    End Using

                    Dim sqlAggiorna As String = "
                        UPDATE f SET LIALIS = NULL FROM Fatture_AS400 f WHERE " & ambito & ";

                        -- Listino della bolla
                        UPDATE f SET LIALIS = b.TLIST
                        FROM Fatture_AS400 f
                        CROSS APPLY (SELECT TOP 1 o.TLIST FROM #Ordtes o
                                     WHERE o.NUFAT = f.MOANFT AND o.DAFFA = f.MOADFT AND o.TBOLL = f.MOANBO AND o.TDTBO = f.MOADBO
                                     ORDER BY o.TLIST) b
                        WHERE " & ambito & ";

                        -- Bolla non trovata: listino più frequente della fattura
                        UPDATE f SET LIALIS = x.TLIST
                        FROM Fatture_AS400 f
                        CROSS APPLY (SELECT TOP 1 o.TLIST FROM #Ordtes o
                                     WHERE o.NUFAT = f.MOANFT AND o.DAFFA = f.MOADFT
                                     GROUP BY o.TLIST ORDER BY COUNT(*) DESC, o.TLIST) x
                        WHERE " & ambito & ";

                        SELECT SUM(CASE WHEN f.LIALIS IS NOT NULL THEN 1 ELSE 0 END), SUM(CASE WHEN f.LIALIS IS NULL THEN 1 ELSE 0 END)
                        FROM Fatture_AS400 f WHERE f.MOAFOR = @for AND (f.MOADBO >= @dataInizio OR f.MOADFT >= @primaFattura);

                        DROP TABLE #Ordtes;"
                    Dim esito As (Integer, Integer)
                    Using cmd As New SqlCommand(sqlAggiorna, conn, trans)
                        cmd.CommandTimeout = 300
                        cmd.Parameters.AddWithValue("@for", FornitoreInalcaAs400)
                        cmd.Parameters.AddWithValue("@dataInizio", dataInizio)
                        cmd.Parameters.AddWithValue("@primaFattura", primaFattura)
                        Using rd As SqlDataReader = cmd.ExecuteReader()
                            rd.Read()
                            esito = (If(rd.IsDBNull(0), 0, rd.GetInt32(0)), If(rd.IsDBNull(1), 0, rd.GetInt32(1)))
                        End Using
                    End Using
                    trans.Commit()
                    Return esito
                Catch
                    trans.Rollback()
                    Throw
                End Try
            End Using
        End Using
    End Function

    Public Function GetListinoInfinity(dataInizio As Date) As DataTable
        Dim dtListino As New DataTable()

        Using conn As New SqlConnection(connectionString)
            conn.Open()

            Dim sql As String =
                "select concat('00', substring(ZX831_Codice_Fornitore, 4 ,6)) AS [FORNITORE], " &
                "dbo.ba_keysog001.KSCODIVA AS PartitaIVAFornitore, " &
                "dbo.ZX831_Articoli_PLU001.ZX831_CodArt_Fornitore AS [CodiceArticoloFornitore], " &
                "ARCODART as [CodiceArticolo], ARDESART AS [DescrizioneArticolo], LDPREZZO AS [PREZZO], " &
                "LDPERSC1 AS Sconto1, LDPERSC2 AS Sconto2, LDPERSC3 AS Sconto3, LDPERSC4 AS Sconto4, " &
                "LDINIVAL as [DataInizioValidita], ldendval as [DataFineValidita], '01EUR' as ValidoPer " &
                "from ba_lisdet001 " &
                "left join dbo.ba_artico001 ON dbo.ba_artico001.ARFLGART = dbo.ba_lisdet001.LDFLGART AND dbo.ba_artico001.ARKEYART = dbo.ba_lisdet001.LDCODART " &
                "left join dbo.ba_artmod ON dbo.ba_artmod.ARFLGART = dbo.ba_artico001.ARFLGART AND dbo.ba_artmod.ARKEYART = dbo.ba_artico001.ARKEYART " &
                "left join dbo.ZX831_Articoli_PLU001 ON dbo.ZX831_Articoli_PLU001.FLGART = dbo.ba_artmod.ARFLGART AND dbo.ZX831_Articoli_PLU001.KEYART = dbo.ba_artmod.ARKEYART " &
                "left join ba_keysog001 on dbo.ZX831_Articoli_PLU001.TIPFOR = ba_keysog001.KSTIPSOG And dbo.ZX831_Articoli_PLU001.codfor = dbo.ba_keysog001.KSCODSOG " &
                "where LDCODLIS = '01 SLA BASE TUTTI   ' and KSCODIVA is not null and ldendval > @dataInizio " &
                "and ZX831_CodArt_Fornitore<>' ' " &
                "order by concat('00', substring(ZX831_Codice_Fornitore, 4 ,6)), ZX831_CodArt_Fornitore, LDINIVAL"

            Using cmd As New SqlCommand(sql, conn)
                cmd.Parameters.AddWithValue("@dataInizio", dataInizio)
                Using reader As SqlDataReader = cmd.ExecuteReader()
                    dtListino.Load(reader)
                End Using
            End Using
        End Using

        ' Aggiunge la colonna CodiceArticoloAs400, recuperata da AS400 (inadati.oacof00f)
        ' incrociando fornitore + codice articolo fornitore
        Dim colCodArtAs400 = dtListino.Columns.Add("CodiceArticoloAs400", GetType(String))
        colCodArtAs400.SetOrdinal(dtListino.Columns("CodiceArticoloFornitore").Ordinal + 1)

        Dim fornitoriDistinti = dtListino.AsEnumerable().
            Select(Function(r) r.Field(Of String)("FORNITORE")).
            Where(Function(f) Not String.IsNullOrWhiteSpace(f)).
            Distinct().ToList()

        Dim mappaCodiciAs400 = GetMappaCodiciArticoloAs400(fornitoriDistinti)

        For Each row As DataRow In dtListino.Rows
            Dim chiave As String = row.Field(Of String)("FORNITORE") & "|" & row.Field(Of String)("CodiceArticoloFornitore")
            Dim codArtAs400 As String = Nothing
            If mappaCodiciAs400.TryGetValue(chiave, codArtAs400) Then
                row("CodiceArticoloAs400") = codArtAs400
            Else
                row("CodiceArticoloAs400") = DBNull.Value
            End If
        Next

        Return dtListino
    End Function

    ''' <summary>
    ''' Recupera da AS400 (inadati.oacof00f) la mappa CodiceArticoloAs400 (COFCOD)
    ''' indicizzata per "Fornitore|CodiceArticoloFornitore" (COFFOR|COFCOF), per i soli
    ''' fornitori indicati. Un'unica query per tutti i fornitori invece di una query per riga.
    ''' </summary>
    Private Function GetMappaCodiciArticoloAs400(fornitori As List(Of String)) As Dictionary(Of String, String)
        Dim mappa As New Dictionary(Of String, String)
        If fornitori Is Nothing OrElse fornitori.Count = 0 Then Return mappa

        Dim as400ConnString As String = "Provider=IBMDA400;Data Source=192.168.2.200;User Id=EDPUSER;Password=EDPUSER;"
        Dim inClause As String = String.Join(",", fornitori.Select(Function(f) "'" & f.Replace("'", "''") & "'"))

        Using conn As New OleDbConnection(as400ConnString)
            conn.Open()

            Dim sql As String = "SELECT COFFOR, COFCOF, COFCOD FROM inadati.oacof00f " &
                                $"WHERE COFSOC='GRD' AND COFFOR IN ({inClause}) AND COFCOF <> ' '"

            Using cmd As New OleDbCommand(sql, conn)
                Using reader As OleDbDataReader = cmd.ExecuteReader(CommandBehavior.SequentialAccess)
                    While reader.Read()
                        Dim fornitore As String = reader("COFFOR").ToString().Trim()
                        Dim codArtFornitore As String = reader("COFCOF").ToString().Trim()
                        Dim codArtAs400 As String = reader("COFCOD").ToString().Trim()
                        Dim chiave As String = fornitore & "|" & codArtFornitore

                        If Not mappa.ContainsKey(chiave) Then
                            mappa(chiave) = codArtAs400
                        End If
                    End While
                End Using
            End Using
        End Using

        Return mappa
    End Function

    Public Sub SalvaListinoInfinitySQL(dt As DataTable, dataInizio As Date, Optional progress As IProgress(Of Integer) = Nothing)
        Dim sqlDelete As String = "DELETE FROM Listini_Acquisto_Infinity WHERE DataFineValidita > @dataInizio"
        Dim sqlInsert As String = "INSERT INTO Listini_Acquisto_Infinity (" &
            "CodiceFornitore, ID_FiscaleIVA_Fornitore, CodiceArticoloFornitore, CodiceArticoloAs400, CodiceArticolo, DescrizioneArticolo, " &
            "PrezzoLordo, Sconto1, Sconto2, Sconto3, Sconto4, DataInizioValidita, DataFineValidita, ValidoPer) " &
            "VALUES (@codfor, @piva, @art, @artas400, @cdart, @desc, @prezzo, @s1, @s2, @s3, @s4, @inizio, @fine, @valper)"

        Using conn As New SqlConnection(connectionString)
            conn.Open()
            Using trans = conn.BeginTransaction()
                Try
                    Using cmdDel As New SqlCommand(sqlDelete, conn, trans)
                        cmdDel.Parameters.AddWithValue("@dataInizio", dataInizio)
                        cmdDel.ExecuteNonQuery()
                    End Using

                    For i As Integer = 0 To dt.Rows.Count - 1
                        Dim row As DataRow = dt.Rows(i)

                        Using cmd As New SqlCommand(sqlInsert, conn, trans)
                            cmd.Parameters.AddWithValue("@codfor", row("FORNITORE"))
                            cmd.Parameters.AddWithValue("@piva", row("PartitaIVAFornitore"))
                            cmd.Parameters.AddWithValue("@art", row("CodiceArticoloFornitore"))
                            cmd.Parameters.AddWithValue("@artas400", If(IsDBNull(row("CodiceArticoloAs400")), DBNull.Value, row("CodiceArticoloAs400")))
                            cmd.Parameters.AddWithValue("@cdart", If(IsDBNull(row("CodiceArticolo")), DBNull.Value, row("CodiceArticolo")))
                            cmd.Parameters.AddWithValue("@desc", If(IsDBNull(row("DescrizioneArticolo")), "", row("DescrizioneArticolo")))
                            cmd.Parameters.AddWithValue("@prezzo", row("PREZZO"))
                            cmd.Parameters.AddWithValue("@s1", If(IsDBNull(row("Sconto1")), 0, row("Sconto1")))
                            cmd.Parameters.AddWithValue("@s2", If(IsDBNull(row("Sconto2")), 0, row("Sconto2")))
                            cmd.Parameters.AddWithValue("@s3", If(IsDBNull(row("Sconto3")), 0, row("Sconto3")))
                            cmd.Parameters.AddWithValue("@s4", If(IsDBNull(row("Sconto4")), 0, row("Sconto4")))
                            cmd.Parameters.AddWithValue("@inizio", row("DataInizioValidita"))
                            cmd.Parameters.AddWithValue("@fine", row("DataFineValidita"))
                            cmd.Parameters.AddWithValue("@valper", row("ValidoPer"))
                            cmd.ExecuteNonQuery()
                        End Using

                        If i Mod 100 = 99 Then progress?.Report(i + 1)
                    Next
                    trans.Commit()
                    progress?.Report(dt.Rows.Count)
                Catch ex As Exception
                    trans.Rollback()
                    Throw
                End Try
            End Using
        End Using
    End Sub
End Module
