Imports System.Data.SqlClient
Imports System.Text
Imports IBM.Data.DB2.iSeries

''' <summary>
''' Elimina un'importazione di listino caricata su AS400: i prezzi del fornitore/listino con
''' quella decorrenza (PJVARGRD.OALIA£2L), le registrazioni in GEST_GUA.LISDATINI, le promozioni
''' salvate con quel listino (Promozioni_Acquisto_Aia e listino promo P1-P5/PM su AS400) e la
''' copia dei prezzi in Listini_Acquisto_As400 su SQL Server.
''' Le righe di prezzo AS400 non indicano il tipo di listino (LIATIP): se alla stessa decorrenza
''' sono registrati più tipi (es. Inalca e Inalca Suino) vengono eliminati tutti.
''' </summary>
Public Module ModuloEliminaImportazioneListino

    Private Const ConnStrAS400 As String = "DataSource=192.168.2.200;UserID=edpuser;Password=edpuser;DefaultCollection=inadati"

    Public Class ImportazioneListino
        Public Property Liasoc As String
        Public Property Lialis As String
        Public Property Liaval As String
        Public Property Liafor As String
        Public Property Liadai As Date

        Public ReadOnly Property ValidoPer As String
            Get
                Return Lialis.Trim() & Liaval.Trim()
            End Get
        End Property
    End Class

    Public Class PromoDaEliminare
        Public Property CodiceArticolo As String
        Public Property UM As String
        Public Property Dal As Date
        Public Property Al As Date
    End Class

    Public Class AnalisiEliminazione
        Public Property Importazione As ImportazioneListino
        Public ReadOnly Property TipiRegistrati As New List(Of String)
        Public Property RighePrezzoAS400 As Integer
        Public ReadOnly Property Promo As New List(Of PromoDaEliminare)
        Public Property ListinoPromo As String
        Public Property RighePromoAS400 As Integer
        Public Property RigheSqlListini As Integer

        Public Function Descrizione() As String
            Dim imp = Importazione
            Dim sb As New StringBuilder()
            sb.AppendLine($"Fornitore {imp.Liafor}, listino {imp.Lialis.Trim()}, decorrenza {imp.Liadai:dd/MM/yyyy}")
            sb.AppendLine($"Tipi registrati in LISDATINI: {If(TipiRegistrati.Count = 0, "(nessuno)", String.Join(", ", TipiRegistrati))}")
            sb.AppendLine()
            sb.AppendLine($"Righe di prezzo AS400 da eliminare: {RighePrezzoAS400}")
            sb.AppendLine($"Registrazioni LISDATINI da eliminare: {TipiRegistrati.Count}")
            If Promo.Count > 0 Then
                sb.AppendLine($"Promozioni da eliminare (SQL Server): {Promo.Count}")
                sb.AppendLine($"Promozioni da eliminare su AS400 (listino {ListinoPromo}): {RighePromoAS400}")
            End If
            sb.AppendLine($"Righe Listini_Acquisto_As400 (SQL Server) da eliminare: {RigheSqlListini}")
            Return sb.ToString().TrimEnd()
        End Function
    End Class

    ''' <summary>Elenco delle importazioni registrate in LISDATINI, dalla più recente.</summary>
    Public Function GetImportazioniRegistrate() As DataTable
        Dim dt As New DataTable()
        Using conn As New iDB2Connection(ConnStrAS400)
            conn.Open()
            Using cmd As New iDB2Command(
                "SELECT L.LIADAI AS Decorrenza, L.LIAFOR AS Fornitore, TRIM(L.LIATIP) AS TipoListino, " &
                "L.LIALIS AS Listino, L.LIAVAL AS Valuta, L.LIASOC AS Societa " &
                "FROM GEST_GUA.LISDATINI L ORDER BY L.LIADAI DESC, L.LIAFOR, L.LIALIS, L.LIATIP", conn)
                Using adapter As New iDB2DataAdapter(cmd)
                    adapter.Fill(dt)
                End Using
            End Using
        End Using
        ' AS400 restituisce gli alias in maiuscolo
        For Each nome In {"Decorrenza", "Fornitore", "TipoListino", "Listino", "Valuta", "Societa"}
            dt.Columns(nome).ColumnName = nome
        Next
        Return dt
    End Function

    ''' <summary>Conta cosa verrebbe eliminato, senza modificare nulla.</summary>
    Public Function AnalizzaEliminazione(imp As ImportazioneListino) As AnalisiEliminazione
        Dim an As New AnalisiEliminazione With {.Importazione = imp}

        ' Promozioni salvate con questo listino
        Using conn As New SqlConnection(ModuloImportListiniInfinity.connectionString)
            conn.Open()
            Using cmd As New SqlCommand(
                "SELECT CodiceArticolo, UM, DataInizioValidita, DataFineValidita FROM dbo.Promozioni_Acquisto_Aia " &
                "WHERE CodiceFornitore = @for AND ValidoPer = @vp AND DataListino = @data", conn)
                AggiungiParametriSql(cmd, imp)
                Using rd = cmd.ExecuteReader()
                    While rd.Read()
                        an.Promo.Add(New PromoDaEliminare With {
                            .CodiceArticolo = rd("CodiceArticolo").ToString().Trim(),
                            .UM = If(rd("UM") Is DBNull.Value, "", rd("UM").ToString().Trim()),
                            .Dal = CDate(rd("DataInizioValidita")).Date,
                            .Al = CDate(rd("DataFineValidita")).Date})
                    End While
                End Using
            End Using

            Using cmd As New SqlCommand(SqlListiniAs400("SELECT COUNT(*)"), conn)
                AggiungiParametriSql(cmd, imp)
                an.RigheSqlListini = Convert.ToInt32(cmd.ExecuteScalar())
            End Using
        End Using
        If an.Promo.Count > 0 Then an.ListinoPromo = ListinoPromo(imp.Lialis.Trim())

        Using conn As New iDB2Connection(ConnStrAS400)
            conn.Open()
            Using cmd As New iDB2Command(
                "SELECT TRIM(LIATIP) FROM GEST_GUA.LISDATINI" & WhereLisdatini, conn)
                AggiungiChiaveAS400(cmd, imp)
                Using rd = cmd.ExecuteReader()
                    While rd.Read()
                        an.TipiRegistrati.Add(rd(0).ToString())
                    End While
                End Using
            End Using

            Using cmd As New iDB2Command("SELECT COUNT(*) FROM PJVARGRD.OALIA£2L" & WherePrezzi, conn)
                AggiungiChiaveAS400(cmd, imp)
                an.RighePrezzoAS400 = Convert.ToInt32(cmd.ExecuteScalar())
            End Using

            For Each p In an.Promo
                Using cmd As New iDB2Command("SELECT COUNT(*) FROM PJVARGRD.OALIA£2L" & WherePromo, conn)
                    AggiungiChiavePromo(cmd, imp, an.ListinoPromo, p)
                    an.RighePromoAS400 += Convert.ToInt32(cmd.ExecuteScalar())
                End Using
            Next
        End Using

        Return an
    End Function

    ''' <summary>
    ''' Esegue l'eliminazione: su AS400 e su SQL Server in due transazioni, confermate solo
    ''' quando entrambe le parti sono andate a buon fine. Restituisce il riepilogo.
    ''' </summary>
    Public Function EseguiEliminazione(an As AnalisiEliminazione) As String
        Dim imp = an.Importazione
        Dim prezzi, lisdatini, promoAS400, promoSql, listiniSql As Integer

        Using connAS As New iDB2Connection(ConnStrAS400), connSql As New SqlConnection(ModuloImportListiniInfinity.connectionString)
            connAS.Open()
            connSql.Open()
            Using transAS As iDB2Transaction = connAS.BeginTransaction(), transSql As SqlTransaction = connSql.BeginTransaction()
                Try
                    Using cmd As New iDB2Command("DELETE FROM PJVARGRD.OALIA£2L" & WherePrezzi, connAS, transAS)
                        AggiungiChiaveAS400(cmd, imp)
                        prezzi = cmd.ExecuteNonQuery()
                    End Using

                    For Each p In an.Promo
                        Using cmd As New iDB2Command("DELETE FROM PJVARGRD.OALIA£2L" & WherePromo, connAS, transAS)
                            AggiungiChiavePromo(cmd, imp, an.ListinoPromo, p)
                            promoAS400 += cmd.ExecuteNonQuery()
                        End Using
                    Next

                    Using cmd As New iDB2Command("DELETE FROM GEST_GUA.LISDATINI" & WhereLisdatini, connAS, transAS)
                        AggiungiChiaveAS400(cmd, imp)
                        lisdatini = cmd.ExecuteNonQuery()
                    End Using

                    Using cmd As New SqlCommand(
                        "DELETE FROM dbo.Promozioni_Acquisto_Aia WHERE CodiceFornitore = @for AND ValidoPer = @vp AND DataListino = @data",
                        connSql, transSql)
                        AggiungiParametriSql(cmd, imp)
                        promoSql = cmd.ExecuteNonQuery()
                    End Using

                    Using cmd As New SqlCommand(SqlListiniAs400("DELETE"), connSql, transSql)
                        AggiungiParametriSql(cmd, imp)
                        listiniSql = cmd.ExecuteNonQuery()
                    End Using
                    ' Il prezzo precedente torna a valere fino al prezzo successivo
                    ModuloImportListiniInfinity.RicalcolaFineListiniAs400(connSql, transSql)

                    transAS.Commit()
                    transSql.Commit()
                Catch
                    Try : transAS.Rollback() : Catch : End Try
                    Try : transSql.Rollback() : Catch : End Try
                    Throw
                End Try
            End Using
        End Using

        Dim sb As New StringBuilder()
        sb.AppendLine($"Importazione del {imp.Liadai:dd/MM/yyyy} (fornitore {imp.Liafor}, listino {imp.Lialis.Trim()}) eliminata.")
        sb.AppendLine()
        sb.AppendLine($"Righe di prezzo AS400 eliminate: {prezzi}")
        sb.AppendLine($"Registrazioni LISDATINI eliminate: {lisdatini}")
        If an.Promo.Count > 0 Then
            sb.AppendLine($"Promozioni eliminate (SQL Server): {promoSql}")
            sb.AppendLine($"Promozioni eliminate su AS400 (listino {an.ListinoPromo}): {promoAS400}")
        End If
        sb.AppendLine($"Righe Listini_Acquisto_As400 eliminate: {listiniSql}")
        Return sb.ToString().TrimEnd()
    End Function

    ''' <summary>Listino AS400 delle promo: P + numero del listino (01 -> P1...), PM per il listino ME (Inalca Sicilia).</summary>
    Public Function ListinoPromo(lialis As String) As String
        If lialis = "ME" Then Return "PM"
        Return "P" & CInt(lialis).ToString()
    End Function

    Private Const WhereLisdatini As String =
        " WHERE LIASOC = @LIASOC AND LIALIS = @LIALIS AND LIAVAL = @LIAVAL AND LIAFOR = @LIAFOR AND LIADAI = @LIADAI"
    Private Const WherePrezzi As String = WhereLisdatini

    Private Const WherePromo As String =
        " WHERE LIASOC = @LIASOC AND LIALIS = @LIALIS AND LIAVAL = @LIAVAL AND LIAFOR = @LIAFOR AND LIAFIL = 0" &
        " AND LIACOD = @LIACOD AND LIAUMA = @LIAUMA AND LIADAI = @LIADAI AND LIADAF = @LIADAF"

    Private Sub AggiungiChiaveAS400(cmd As iDB2Command, imp As ImportazioneListino)
        cmd.Parameters.AddWithValue("@LIASOC", imp.Liasoc)
        cmd.Parameters.AddWithValue("@LIALIS", imp.Lialis)
        cmd.Parameters.AddWithValue("@LIAVAL", imp.Liaval)
        cmd.Parameters.AddWithValue("@LIAFOR", imp.Liafor)
        cmd.Parameters.AddWithValue("@LIADAI", imp.Liadai.ToString("yyyy-MM-dd"))
    End Sub

    Private Sub AggiungiChiavePromo(cmd As iDB2Command, imp As ImportazioneListino, lialisPromo As String, p As PromoDaEliminare)
        cmd.Parameters.AddWithValue("@LIASOC", imp.Liasoc)
        cmd.Parameters.AddWithValue("@LIALIS", lialisPromo)
        cmd.Parameters.AddWithValue("@LIAVAL", imp.Liaval)
        cmd.Parameters.AddWithValue("@LIAFOR", imp.Liafor)
        cmd.Parameters.AddWithValue("@LIACOD", p.CodiceArticolo)
        cmd.Parameters.AddWithValue("@LIAUMA", p.UM)
        cmd.Parameters.AddWithValue("@LIADAI", p.Dal.ToString("yyyy-MM-dd"))
        cmd.Parameters.AddWithValue("@LIADAF", p.Al.ToString("yyyy-MM-dd"))
    End Sub

    Private Sub AggiungiParametriSql(cmd As SqlCommand, imp As ImportazioneListino)
        cmd.Parameters.AddWithValue("@for", imp.Liafor.Trim())
        cmd.Parameters.AddWithValue("@vp", imp.ValidoPer)
        cmd.Parameters.Add("@data", SqlDbType.Date).Value = imp.Liadai
    End Sub

    ' In Listini_Acquisto_As400 ValidoPer è CONCAT(LIALIS, LIAVAL): il confronto ignora gli spazi finali
    Private Function SqlListiniAs400(azione As String) As String
        Return azione & " FROM dbo.Listini_Acquisto_As400 " &
               "WHERE CodiceFornitore = @for AND ValidoPer = @vp AND DataInizioValidita = @data"
    End Function

End Module
