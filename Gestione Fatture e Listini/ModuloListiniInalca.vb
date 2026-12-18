Imports System.Globalization
Imports System.Text.RegularExpressions

''' <summary>
''' Listini Inalca (fornitore AS400 00007003), riconosciuti dal nome del file:
''' - "... CAPO D'ORLANDO ..." (PDF)                    -> Inalca Sicilia, listino ME (con promozioni PM)
''' - "Listino Guardamiglio Sicilia Settimana NN" (PDF) -> Inalca Guardamiglio Sicilia, listino ME
''' - "... MONTAGNA ..." (Excel)                         -> Inalca Suino, listino 71
''' - "Listino Guardamiglio NN" (Excel)                  -> Inalca, listino 71, e insieme
'''                                                         Inalca Guardamiglio, listino GM (+0,50 €/kg)
''' </summary>
Public Module ModuloListiniInalca

    Public Const TipoCapoDOrlando As String = "Inalca Sicilia"
    Public Const TipoGuardamiglioSicilia As String = "Inalca Guardamiglio Sicilia"
    Public Const TipoBase As String = "Inalca"
    Public Const TipoGuardamiglio As String = "Inalca Guardamiglio"
    Public Const TipoSuino As String = "Inalca Suino"

    ''' <summary>Maggiorazione del listino GM rispetto al listino 71, in euro al kg.</summary>
    Public Const MaggiorazioneGM As Decimal = 0.5D

    Private ReadOnly Mesi As String() = {"gennaio", "febbraio", "marzo", "aprile", "maggio", "giugno",
                                         "luglio", "agosto", "settembre", "ottobre", "novembre", "dicembre"}

    ''' <summary>Tipo di listino Inalca dal nome del file, Nothing se non riconosciuto.</summary>
    Public Function TipoListinoInalca(percorso As String) As String
        Dim nome As String = Regex.Replace(IO.Path.GetFileNameWithoutExtension(percorso).ToUpperInvariant(), "[\s_]+", " ").Trim()
        If Regex.IsMatch(nome, "CAPO\s*D\W?\s*ORLANDO") Then Return TipoCapoDOrlando
        If nome.Contains("MONTAGNA") Then Return TipoSuino
        If nome.StartsWith("LISTINO GUARDAMIGLIO SICILIA") Then Return TipoGuardamiglioSicilia
        If nome.StartsWith("LISTINO GUARDAMIGLIO") Then Return TipoBase
        Return Nothing
    End Function

    Public Function IsListinoPdf(tipo As String) As Boolean
        Return tipo = TipoCapoDOrlando OrElse tipo = TipoGuardamiglioSicilia
    End Function

    ''' <summary>
    ''' Tipo di listino dal nome del file; se il nome non viene riconosciuto lo fa scegliere da un
    ''' elenco (solo i listini PDF se soloPdf). Nothing se l'utente annulla.
    ''' </summary>
    Public Function TipoListinoInalcaOScelta(owner As IWin32Window, percorso As String, soloPdf As Boolean) As String
        Dim tipo As String = TipoListinoInalca(percorso)
        If tipo IsNot Nothing AndAlso (Not soloPdf OrElse IsListinoPdf(tipo)) Then Return tipo

        Dim scelte As New List(Of (Tipo As String, Testo As String)) From {
            (TipoCapoDOrlando, "Sicilia Capo d'Orlando (PDF) - listino ME, con promozioni PM"),
            (TipoGuardamiglioSicilia, "Guardamiglio Sicilia (PDF) - listino ME")}
        If Not soloPdf Then
            scelte.Add((TipoBase, "Inalca base (Excel, prezzi in colonna E) - listino 71 + Guardamiglio GM (+0,50 €/kg)"))
            scelte.Add((TipoSuino, "Suino MONTAGNA (Excel, colonna ""Prezzo settimana corrente"") - listino 71"))
        End If

        Return ScegliTipoListino(owner, "Listino Inalca", percorso, scelte)
    End Function

    ''' <summary>Lunedì della settimana ISO indicata, nell'anno che la rende più vicina a oggi.</summary>
    Public Function LunediSettimana(settimana As Integer) As Date
        Dim migliore As Date = Date.MinValue
        For anno As Integer = Date.Today.Year - 1 To Date.Today.Year + 1
            Dim quattroGennaio As New Date(anno, 1, 4)
            Dim lunedi As Date = quattroGennaio.AddDays(-((CInt(quattroGennaio.DayOfWeek) + 6) Mod 7)).AddDays((settimana - 1) * 7)
            If migliore = Date.MinValue OrElse Math.Abs((lunedi - Date.Today).TotalDays) < Math.Abs((migliore - Date.Today).TotalDays) Then migliore = lunedi
        Next
        Return migliore
    End Function

    ''' <summary>Numero della settimana nel nome del file ("Settimana 45", "Sett. 45", "Guardamiglio 45").</summary>
    Public Function SettimanaDaNome(percorso As String) As Integer?
        Dim nome As String = IO.Path.GetFileNameWithoutExtension(percorso)
        Dim m As Match = Regex.Match(nome, "(?:settimana|sett\.?|guardamiglio)\s*(\d{1,2})(?!\d)", RegexOptions.IgnoreCase)
        If m.Success Then
            Dim n As Integer = CInt(m.Groups(1).Value)
            If n >= 1 AndAlso n <= 53 Then Return n
        End If
        Return Nothing
    End Function

    ''' <summary>Decorrenza da un testo come "2 Novembre        8 Novembre" (la prima data), anno più vicino a oggi.</summary>
    Private Function DataDaTesto(testo As String) As Date?
        Dim m As Match = Regex.Match(testo, "(\d{1,2})\s+(" & String.Join("|", Mesi) & ")", RegexOptions.IgnoreCase)
        If Not m.Success Then Return Nothing
        Dim giorno As Integer = CInt(m.Groups(1).Value)
        Dim mese As Integer = Array.IndexOf(Mesi, m.Groups(2).Value.ToLowerInvariant()) + 1
        Dim migliore As Date? = Nothing
        For anno As Integer = Date.Today.Year - 1 To Date.Today.Year + 1
            If giorno > Date.DaysInMonth(anno, mese) Then Continue For
            Dim d As New Date(anno, mese, giorno)
            If Not migliore.HasValue OrElse Math.Abs((d - Date.Today).TotalDays) < Math.Abs((migliore.Value - Date.Today).TotalDays) Then migliore = d
        Next
        Return migliore
    End Function

    Private Function Testo(v As Object) As String
        If v Is Nothing OrElse v Is DBNull.Value Then Return ""
        Return v.ToString().Trim()
    End Function

    Private Function Prezzo(v As Object) As Decimal?
        If v Is Nothing OrElse v Is DBNull.Value Then Return Nothing
        Dim d As Decimal
        If TypeOf v Is Double Then
            d = CDec(Math.Round(CDbl(v), 4))
        ElseIf Not Decimal.TryParse(v.ToString().Trim().Replace(",", "."), NumberStyles.Number, CultureInfo.InvariantCulture, d) Then
            Return Nothing
        End If
        If d <= 0 Then Return Nothing
        Return d
    End Function

    ' Codice articolo Inalca: 5-6 caratteri alfanumerici con almeno una cifra (es. 12156, 121M3)
    Private Function CodiceValido(codice As String) As Boolean
        Return Regex.IsMatch(codice, "^[A-Za-z0-9]{5,6}$") AndAlso Regex.IsMatch(codice, "\d")
    End Function

    Private Function NuovaTabella() As DataTable
        Dim dt As New DataTable()
        dt.Columns.Add("Codice")
        dt.Columns.Add("Descrizione")
        dt.Columns.Add("UM")
        dt.Columns.Add("Netto")
        Return dt
    End Function

    Private Sub AggiungiRiga(dt As DataTable, codice As String, descrizione As String, netto As Decimal)
        dt.Rows.Add(codice, descrizione, "KG", netto.ToString(CultureInfo.InvariantCulture))
    End Sub

    ''' <summary>
    ''' Excel "Listino Guardamiglio NN": codice in colonna B, descrizione in C, prezzi della settimana
    ''' in colonna E. La decorrenza è la prima data in testa alla colonna E ("2 Novembre  8 Novembre");
    ''' in mancanza, il lunedì della settimana indicata sotto (o nel nome del file).
    ''' </summary>
    Public Function LeggiListinoBase(percorso As String) As (Righe As DataTable, Decorrenza As Date?)
        Dim dt As DataTable = NuovaTabella()
        Dim foglio As DataTable = LeggiFileExcel(percorso).Tables(0)
        Const ColCodice As Integer = 1, ColDescrizione As Integer = 2, ColPrezzo As Integer = 4
        If foglio.Columns.Count <= ColPrezzo Then Return (dt, Nothing)

        Dim decorrenza As Date? = Nothing
        For r As Integer = 0 To Math.Min(foglio.Rows.Count, 10) - 1
            decorrenza = DataDaTesto(Testo(foglio.Rows(r)(ColPrezzo)))
            If decorrenza.HasValue Then Exit For
        Next
        If Not decorrenza.HasValue Then
            Dim sett As Integer? = SettimanaDaNome(percorso)
            If sett.HasValue Then decorrenza = LunediSettimana(sett.Value)
        End If

        For Each riga As DataRow In foglio.Rows
            Dim codice As String = Testo(riga(ColCodice))
            Dim p As Decimal? = Prezzo(riga(ColPrezzo))
            If Not CodiceValido(codice) OrElse Not p.HasValue Then Continue For
            AggiungiRiga(dt, codice, Testo(riga(ColDescrizione)), p.Value)
        Next
        Return (dt, decorrenza)
    End Function

    ''' <summary>
    ''' Excel suino "MONTAGNA": decorrenza dopo "Validità listino: da ordini del", prezzi nella colonna
    ''' "Prezzo settimana corrente", codice nella colonna "Cod. Fornitore".
    ''' </summary>
    Public Function LeggiListinoMontagna(percorso As String) As (Righe As DataTable, Decorrenza As Date?)
        Dim dt As DataTable = NuovaTabella()
        Dim foglio As DataTable = LeggiFileExcel(percorso).Tables(0)
        Dim decorrenza As Date? = Nothing
        Dim rigaIntest As Integer = -1, colCodice As Integer = 0, colDescrizione As Integer = 1, colPrezzo As Integer = -1

        For r As Integer = 0 To Math.Min(foglio.Rows.Count, 40) - 1
            For c As Integer = 0 To foglio.Columns.Count - 1
                Dim t As String = Testo(foglio.Rows(r)(c))
                If Not decorrenza.HasValue AndAlso Regex.IsMatch(t, "da\s+ordini\s+del", RegexOptions.IgnoreCase) Then
                    ' La data è nel testo stesso o in una delle celle successive della riga
                    Dim m As Match = Regex.Match(t, "(\d{1,2})[/.-](\d{1,2})[/.-](\d{2,4})")
                    If m.Success Then
                        Dim anno As Integer = CInt(m.Groups(3).Value) : If anno < 100 Then anno += 2000
                        decorrenza = New Date(anno, CInt(m.Groups(2).Value), CInt(m.Groups(1).Value))
                    End If
                    For c2 As Integer = c + 1 To foglio.Columns.Count - 1
                        If decorrenza.HasValue Then Exit For
                        Dim v As Object = foglio.Rows(r)(c2)
                        If TypeOf v Is Date Then
                            decorrenza = CDate(v).Date
                        Else
                            Dim d As Date
                            If Date.TryParse(Testo(v), CultureInfo.GetCultureInfo("it-IT"), DateTimeStyles.None, d) Then decorrenza = d.Date
                        End If
                    Next
                End If
                If colPrezzo < 0 AndAlso Regex.IsMatch(t, "prezzo.*settimana\s+corrente", RegexOptions.IgnoreCase) Then
                    colPrezzo = c : rigaIntest = r
                End If
            Next
            If colPrezzo >= 0 Then
                For c As Integer = 0 To foglio.Columns.Count - 1
                    Dim t As String = Testo(foglio.Rows(rigaIntest)(c)).ToLowerInvariant()
                    If t.StartsWith("cod") Then colCodice = c
                    If t.StartsWith("descr") Then colDescrizione = c
                Next
                Exit For
            End If
        Next
        If colPrezzo < 0 Then Throw New ApplicationException("Nel file non trovo la colonna ""Prezzo settimana corrente"".")
        If Not decorrenza.HasValue Then
            Dim sett As Integer? = SettimanaDaNome(percorso)
            If sett.HasValue Then decorrenza = LunediSettimana(sett.Value)
        End If

        For r As Integer = rigaIntest + 1 To foglio.Rows.Count - 1
            Dim codice As String = Testo(foglio.Rows(r)(colCodice))
            Dim p As Decimal? = Prezzo(foglio.Rows(r)(colPrezzo))
            If Not CodiceValido(codice) OrElse Not p.HasValue Then Continue For
            AggiungiRiga(dt, codice, Testo(foglio.Rows(r)(colDescrizione)), p.Value)
        Next
        Return (dt, decorrenza)
    End Function

    ''' <summary>
    ''' Eccezione: articoli (codice fornitore) presenti sia nel listino base sia nel suino MONTAGNA.
    ''' Nel listino 71 vale il prezzo del base, nel listino GM il prezzo del MONTAGNA (non base + 0,50).
    ''' 17183 = AS400 12916 MEZZ.SUINO *E* MAC.GERMANIA.
    ''' </summary>
    Public ReadOnly CodiciGMDaSuino As String() = {"17183"}

    Public Function IsEccezioneGM(codiceFornitore As String) As Boolean
        Return CodiciGMDaSuino.Contains(If(codiceFornitore, "").Trim())
    End Function

    ''' <summary>Righe del listino senza le eccezioni GM (o solo quelle, se soloEccezioni).</summary>
    Public Function FiltraEccezioniGM(righe As DataTable, soloEccezioni As Boolean) As DataTable
        Dim t As DataTable = righe.Clone()
        For Each r As DataRow In righe.Rows
            If IsEccezioneGM(r("Codice").ToString()) = soloEccezioni Then t.ImportRow(r)
        Next
        Return t
    End Function

    ''' <summary>Copia del listino 71 con i prezzi maggiorati di 0,50 €/kg, per il listino GM (senza le eccezioni, che vengono dal MONTAGNA).</summary>
    Public Function ListinoGM(righe71 As DataTable) As DataTable
        Dim gm As DataTable = FiltraEccezioniGM(righe71, soloEccezioni:=False)
        For Each r As DataRow In gm.Rows
            Dim p As Decimal? = Prezzo(r("Netto"))
            If p.HasValue Then r("Netto") = (p.Value + MaggiorazioneGM).ToString(CultureInfo.InvariantCulture)
        Next
        Return gm
    End Function

End Module
