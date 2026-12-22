# Copia della cask del tap ic8tem/homebrew-tap (Casks/ya-prop.rb), aggiornata da sola ogni giorno nel tap.
cask "ya-prop" do
  arch arm: "apple-silicon", intel: "intel"

  version "1.3.1"
  sha256 arm:   "e362ad71d6d7d023093ae11e3bf626dc19e51c10e6195a28e843cb504d3849c1",
         intel: "5c1c4b74f50f9ffe5aa9f77405ac28ddcf9c11424d0d763102ff972b82eebd4b"

  url "https://github.com/ic8tem/ya-prop/releases/download/v#{version}/YA-PROP-#{version}-mac-#{arch}-app.zip"
  name "YA-PROP"
  desc "Spot map of a callsign with VOACAP propagation for radio amateurs"
  homepage "https://github.com/ic8tem/ya-prop"

  livecheck do
    url :url
    strategy :github_latest
  end

  depends_on macos: :sonoma

  app "YA-PROP.app", target: "YA-PROP/YA-PROP.app"

  zap trash: "/Applications/YA-PROP"

  caveats <<~EOS
    YA-PROP is not notarized by Apple. On first launch macOS may block it:
    open System Settings > Privacy & Security and click "Open Anyway".
    YA-PROP non è notarizzato da Apple. Al primo avvio macOS può bloccarlo:
    Impostazioni di Sistema > Privacy e sicurezza > "Apri comunque".

    Settings (YA-PROP.ini) and the Dati folder are kept in /Applications/YA-PROP.
    Impostazioni (YA-PROP.ini) e cartella Dati stanno in /Applications/YA-PROP.
  EOS
end
