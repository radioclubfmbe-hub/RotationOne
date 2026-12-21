# Versuz Music Planner 0.6.48

- Waveform-annulering veroorzaakt geen onbehandelde `OperationCanceledException` meer.
- Snel wisselen tussen songs stopt een lopende waveformtaak stil en veilig.
- Een geannuleerde waveform wordt niet in de cache opgeslagen.
- De vorige `CancellationTokenSource` wordt correct opgeruimd.
- Waveformfouten worden in de interface getoond zonder de applicatie te sluiten.
