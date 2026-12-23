# Copia della cask del tap ic8tem/homebrew-tap (Casks/ya-prop.rb), aggiornata da sola ogni giorno nel tap.
cask "ya-prop" do
  arch arm: "apple-silicon", intel: "intel"

  version "1.2.0"
  sha256 arm:   "edd4864648fd121e7fa99826566ff32d5740c5a7779211545b75b1fed0a58d12",
         intel: "dc63fbb5d461fac6dda9d3097b293cf24a6ff47b2720c4b47e8b131b8130bbad"

  url "https://github.com/ic8tem/ya-prop/releases/download/v#{version}/YA-PROP-#{version}-mac-#{arch}-app.zip"
  name "YA-PROP"
  desc "HF propagation maps from your station, computed with VOACAP"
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
