Imports System.Data.SqlClient
Imports System.Text
Imports IBM.Data.DB2.iSeries

''' <summary>
''' Riscrive su AS400 (PJVARGRD.OALIA£2L, listino 01) i prezzi del fornitore MD (F31000999 su
''' Infinity, 00000999 su AS400) prendendoli dal listino Infinity '01 SLA BASE TUTTI'.
''' Da una data di inizio validità in poi i prezzi AS400 del fornitore vengono cancellati e
''' reinseriti da Infinity, in un'unica transazione (OALIA00F è sotto journal): se un
''' inserimento fallisce, anche la cancellazione viene annullata.
''' Il codice articolo AS400 (LIACOD) si ricava da INADATI.OACOF00F (COFCOD) con
''' COFFOR = 00000999 e COFCOF = codice articolo fornitore di Infinity.
''' </summary>
Public Module ModuloListinoInfinityVersoAS400

    Public Const FornitoreInfinity As String = "F31000999"
    Public Const FornitoreAS400 As String = "00000999"
    Public Const ListinoAS400 As String = "01"
    Public Const GiorniNotturno As Integer = 90

    Private Const ConnStrAS400 As String = "DataSource=192.168.2.200;UserID=edpuser;Password=edpuser;DefaultCollection=inadati"

    Public Class RigaListinoMD
        Public Property CodiceArticolo As String
        Public Property Descrizione As String
        Public Property CodiceArticoloFornitore As String
        Public Property CodiceAS400 As String
        Public Property UM As String
        Public Property Prezzo As Decimal
        Public Property InizioValidita As Date
    End Class

    Public Class EsitoListinoMD
        Public Property Dal As Date
        Public Property Al As Date
        Public Property RigheInfinity As Integer
        ''' <summary>Righe AS400 del fornitore con inizio validità dal giorno Dal in poi: verranno cancellate.</summary>
        Public Property RigheAS400DaCancellare As Integer
        Public ReadOnly Property DaInserire As New List(Of RigaListinoMD)
        Public Property Invariate As Integer
        Public Property Nuove As Integer
        Public ReadOnly Property PrezzoCambiato As New List(Of String)
        Public ReadOnly Property SoloSuAS400 As New List(Of String)
        Public ReadOnly Property SenzaCodiceAS400 As New List(Of String)
        Public ReadOnly Property DoppioniInfinity As New List(Of String)
        Public Property Cancellate As Integer
        Public Property Inserite As Integer
        Public Property Eseguito As Boolean

        ''' <summary>Testo di riepilogo; maxDettagli limita le righe elencate per ogni gruppo.</summary>
        Public Function Riepilogo(Optional maxDettagli As Integer = Integer.MaxValue) As String
            Dim sb As New StringBuilder()
            sb.AppendLine($"Inizio validità dal {Dal:dd/MM/yyyy} al {Al:dd/MM/yyyy}")
            sb.AppendLine($"Righe lette da Infinity: {RigheInfinity}")
            If Eseguito Then
                sb.AppendLine($"Righe cancellate su AS400: {Cancellate}")
                sb.AppendLine($"Righe inserite su AS400: {Inserite}")
            Else
                sb.AppendLine($"Righe AS400 da cancellare: {RigheAS400DaCancellare}")
                sb.AppendLine($"Righe da inserire: {DaInserire.Count}  (invariate {Invariate}, nuove {Nuove}, prezzo cambiato {PrezzoCambiato.Count})")
            End If
            AggiungiDettagli(sb, $"Prezzo cambiato rispetto ad AS400: {PrezzoCambiato.Count}", PrezzoCambiato, maxDettagli)
            AggiungiDettagli(sb, $"Presenti solo su AS400, non verranno riscritte: {SoloSuAS400.Count}", SoloSuAS400, maxDettagli)
            AggiungiDettagli(sb, $"Senza codice articolo AS400 (OACOF00F), non caricate: {SenzaCodiceAS400.Count}", SenzaCodiceAS400, maxDettagli)
            AggiungiDettagli(sb, $"Doppioni su Infinity (stesso articolo e data), caricato il primo: {DoppioniInfinity.Count}", DoppioniInfinity, maxDettagli)
            Return sb.ToString().TrimEnd()
        End Function

        Private Shared Sub AggiungiDettagli(sb As StringBuilder, titolo As String, righe As List(Of String), max As Integer)
            If righe.Count = 0 Then Return
            sb.AppendLine()
            sb.AppendLine(titolo)
            For Each r In righe.Take(max)
                sb.AppendLine("  " & r)
            Next
            If righe.Count > max Then sb.AppendLine($"  ... e altre {righe.Count - max}")
        End Sub
    End Class

    ''' <summary>
    ''' Legge il listino MD da Infinity con inizio validità tra <paramref name="dal"/> e
    ''' <paramref name="al"/> e lo confronta con le righe AS400 del fornitore dal giorno
    ''' <paramref name="dal"/> in poi. Non scrive nulla.
    ''' </summary>
    Public Function PreparaListinoMD(dal As Date, al As Date) As EsitoListinoMD
        Dim esito As New EsitoListinoMD With {.Dal = dal.Date, .Al = al.Date}
        Dim dtInfinity As DataTable = LeggiListinoInfinity(esito.Dal, esito.Al)
        esito.RigheInfinity = dtInfinity.Rows.Count

        Dim mappaCodici As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
        Dim prezziAS400 As New Dictionary(Of String, Decimal)()

        Using conn As New iDB2Connection(ConnStrAS400)
            conn.Open()

            Using cmd As New iDB2Command(
                "SELECT COFCOF, COFCOD FROM INADATI.OACOF00F WHERE COFSOC = 'GRD' AND COFFOR = @COFFOR AND COFCOF <> ' '", conn)
                cmd.Parameters.AddWithValue("@COFFOR", FornitoreAS400)
                Using rd = cmd.ExecuteReader()
                    While rd.Read()
                        Dim cof As String = rd("COFCOF").ToString().Trim()
                        If Not mappaCodici.ContainsKey(cof) Then mappaCodici(cof) = rd("COFCOD").ToString().Trim()
                    End While
                End Using
            End Using

            ' Stesso filtro della cancellazione
            Using cmd As New iDB2Command(
                "SELECT LIACOD, LIADAI, LIAPRZ FROM PJVARGRD.OALIA£2L" &
                " WHERE LIASOC = 'GRD' AND LIALIS = @LIALIS AND LIAFOR = @LIAFOR AND LIADAI >= @LIADAI", conn)
                cmd.Parameters.AddWithValue("@LIALIS", ListinoAS400)
                cmd.Parameters.AddWithValue("@LIAFOR", FornitoreAS400)
                cmd.Parameters.AddWithValue("@LIADAI", esito.Dal.ToString("yyyy-MM-dd"))
                Using rd = cmd.ExecuteReader()
                    While rd.Read()
                        esito.RigheAS400DaCancellare += 1
                        prezziAS400(ChiaveRiga(rd("LIACOD").ToString(), CDate(rd("LIADAI")))) = Convert.ToDecimal(rd("LIAPRZ"))
                    End While
                End Using
            End Using
        End Using

        Dim chiaviInfinity As New Dictionary(Of String, Decimal)()
        For Each r As DataRow In dtInfinity.Rows
            Dim riga As New RigaListinoMD With {
                .CodiceArticolo = TestoCampo(r, "CodiceArticolo"),
                .Descrizione = TestoCampo(r, "Descrizione"),
                .CodiceArticoloFornitore = TestoCampo(r, "CodiceArticoloFornitore"),
                .UM = TestoCampo(r, "UM"),
                .Prezzo = Math.Round(Convert.ToDecimal(r("Prezzo")), 4, MidpointRounding.AwayFromZero),
                .InizioValidita = CDate(r("InizioValidita")).Date
            }

            Dim cod As String = Nothing
            If riga.CodiceArticoloFornitore = "" OrElse Not mappaCodici.TryGetValue(riga.CodiceArticoloFornitore, cod) OrElse cod = "" Then
                esito.SenzaCodiceAS400.Add($"{riga.CodiceArticolo} {riga.Descrizione} (cod. fornitore '{riga.CodiceArticoloFornitore}') dal {riga.InizioValidita:dd/MM/yyyy}")
                Continue For
            End If
            riga.CodiceAS400 = cod

            Dim chiave As String = ChiaveRiga(cod, riga.InizioValidita)
            Dim prezzoGiaLetto As Decimal
            If chiaviInfinity.TryGetValue(chiave, prezzoGiaLetto) Then
                If prezzoGiaLetto <> riga.Prezzo Then
                    esito.DoppioniInfinity.Add($"{cod} {riga.Descrizione} dal {riga.InizioValidita:dd/MM/yyyy}: {prezzoGiaLetto:0.0000} e {riga.Prezzo:0.0000}")
                End If
                Continue For
            End If
            chiaviInfinity(chiave) = riga.Prezzo
            esito.DaInserire.Add(riga)

            Dim prezzoAS400 As Decimal
            If Not prezziAS400.TryGetValue(chiave, prezzoAS400) Then
                esito.Nuove += 1
            ElseIf prezzoAS400 = riga.Prezzo Then
                esito.Invariate += 1
            Else
                esito.PrezzoCambiato.Add($"{cod} {riga.Descrizione} dal {riga.InizioValidita:dd/MM/yyyy}: AS400 {prezzoAS400:0.0000} -> Infinity {riga.Prezzo:0.0000}")
            End If
        Next

        For Each kv In prezziAS400
            If Not chiaviInfinity.ContainsKey(kv.Key) Then
                Dim parti = kv.Key.Split("|"c)
                esito.SoloSuAS400.Add($"{parti(0)} dal {Date.ParseExact(parti(1), "yyyyMMdd", Nothing):dd/MM/yyyy}: {kv.Value:0.0000}")
            End If
        Next

        Return esito
    End Function

    ''' <summary>
    ''' Cancella i prezzi AS400 del fornitore dal giorno esito.Dal in poi e inserisce le righe
    ''' preparate da PreparaListinoMD, in un'unica transazione. Se Infinity non ha restituito
    ''' righe da inserire non tocca nulla, per non svuotare il listino per un errore di lettura.
    ''' </summary>
    Public Sub CaricaListinoMDSuAS400(esito As EsitoListinoMD, Optional progress As IProgress(Of Integer) = Nothing)
        If esito.DaInserire.Count = 0 Then
            Throw New InvalidOperationException("Nessuna riga da Infinity: il listino AS400 non viene modificato.")
        End If

        Const sqlDelete As String =
            "DELETE FROM PJVARGRD.OALIA£2L" &
            " WHERE LIASOC = 'GRD' AND LIALIS = @LIALIS AND LIAFOR = @LIAFOR AND LIADAI >= @LIADAI"
        Const sqlInsert As String =
            "INSERT INTO PJVARGRD.OALIA£2L " &
            "(LIASOC, LIAUNT, LIALIS, LIAVAL, LIAFOR, LIACLV, LIACOD, LIAUMA, LIAPRZ, " &
            " LIASC1, LIASC2, LIASC3, LIASC4, LIASCQ, LIADAI, LIADAF, LIAFIL, LIAMAG) " &
            "VALUES ('GRD', '', @LIALIS, 'EUR ', @LIAFOR, '', @LIACOD, @LIAUMA, @LIAPRZ, " &
            "        0, 0, 0, 0, 0, @LIADAI, '9999-12-31', 0, '')"

        Using conn As New iDB2Connection(ConnStrAS400)
            conn.Open()
            Using trans As iDB2Transaction = conn.BeginTransaction()
                Try
                    Dim cancellate As Integer
                    Using cmd As New iDB2Command(sqlDelete, conn, trans)
                        cmd.Parameters.AddWithValue("@LIALIS", ListinoAS400)
                        cmd.Parameters.AddWithValue("@LIAFOR", FornitoreAS400)
                        cmd.Parameters.AddWithValue("@LIADAI", esito.Dal.ToString("yyyy-MM-dd"))
                        cancellate = cmd.ExecuteNonQuery()
                    End Using

                    For i As Integer = 0 To esito.DaInserire.Count - 1
                        Dim riga = esito.DaInserire(i)
                        Try
                            Using cmd As New iDB2Command(sqlInsert, conn, trans)
                                cmd.Parameters.AddWithValue("@LIALIS", ListinoAS400)
                                cmd.Parameters.AddWithValue("@LIAFOR", FornitoreAS400)
                                cmd.Parameters.AddWithValue("@LIACOD", riga.CodiceAS400)
                                cmd.Parameters.AddWithValue("@LIAUMA", riga.UM)
                                cmd.Parameters.AddWithValue("@LIAPRZ", riga.Prezzo)
                                cmd.Parameters.AddWithValue("@LIADAI", riga.InizioValidita.ToString("yyyy-MM-dd"))
                                cmd.ExecuteNonQuery()
                            End Using
                        Catch ex As Exception
                            Throw New Exception($"Inserimento di {riga.CodiceAS400} dal {riga.InizioValidita:dd/MM/yyyy} fallito, nessuna modifica salvata su AS400: {ex.Message}", ex)
                        End Try
                        progress?.Report(i + 1)
                    Next

                    trans.Commit()
                    esito.Cancellate = cancellate
                    esito.Inserite = esito.DaInserire.Count
                    esito.Eseguito = True
                Catch
                    trans.Rollback()
                    Throw
                End Try
            End Using
        End Using
    End Sub

    Private Function LeggiListinoInfinity(dal As Date, al As Date) As DataTable
        Const sql As String =
            "SELECT ARCODART AS CodiceArticolo, ARDESART AS Descrizione, " &
            "dbo.ZX831_Articoli_PLU001.ZX831_CodArt_Fornitore AS CodiceArticoloFornitore, " &
            "LDUNIMIS AS UM, LDPREZZO AS Prezzo, LDINIVAL AS InizioValidita " &
            "FROM ba_lisdet001 " &
            "LEFT JOIN dbo.ba_artico001 ON dbo.ba_artico001.ARFLGART = dbo.ba_lisdet001.LDFLGART AND dbo.ba_artico001.ARKEYART = dbo.ba_lisdet001.LDCODART " &
            "LEFT JOIN dbo.ba_artmod ON dbo.ba_artmod.ARFLGART = dbo.ba_artico001.ARFLGART AND dbo.ba_artmod.ARKEYART = dbo.ba_artico001.ARKEYART " &
            "LEFT JOIN dbo.ZX831_Articoli_PLU001 ON dbo.ZX831_Articoli_PLU001.FLGART = dbo.ba_artmod.ARFLGART AND dbo.ZX831_Articoli_PLU001.KEYART = dbo.ba_artmod.ARKEYART " &
            "LEFT JOIN ba_keysog001 ON dbo.ZX831_Articoli_PLU001.TIPFOR = ba_keysog001.KSTIPSOG AND dbo.ZX831_Articoli_PLU001.codfor = dbo.ba_keysog001.KSCODSOG " &
            "WHERE LDCODLIS = '01 SLA BASE TUTTI   ' " &
            "AND dbo.ba_lisdet001.LDINIVAL >= @Dal AND dbo.ba_lisdet001.LDINIVAL <= @Al " &
            "AND ba_keysog001.KSDESCRI <> ' ' AND dbo.ba_lisdet001.LDENDVAL > '20260101' " &
            "AND ZX831_Codice_Fornitore = @Fornitore " &
            "ORDER BY ARCODART, LDENDVAL"

        Dim dt As New DataTable()
        Using conn As New SqlConnection(ModuloImportListiniInfinity.connectionString)
            conn.Open()
            Using cmd As New SqlCommand(sql, conn)
                cmd.Parameters.Add("@Dal", SqlDbType.DateTime).Value = dal
                cmd.Parameters.Add("@Al", SqlDbType.DateTime).Value = al
                cmd.Parameters.AddWithValue("@Fornitore", FornitoreInfinity)
                Using rd = cmd.ExecuteReader()
                    dt.Load(rd)
                End Using
            End Using
        End Using
        Return dt
    End Function

    Private Function ChiaveRiga(codice As String, inizio As Date) As String
        Return codice.Trim().ToUpperInvariant() & "|" & inizio.ToString("yyyyMMdd")
    End Function

    Private Function TestoCampo(r As DataRow, colonna As String) As String
        Return If(r(colonna) Is DBNull.Value, "", r(colonna).ToString().Trim())
    End Function

End Module
