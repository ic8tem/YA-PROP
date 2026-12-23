# Copia della cask del tap ic8tem/homebrew-tap (Casks/ya-prop.rb), aggiornata da sola ogni giorno nel tap.
cask "ya-prop" do
  arch arm: "apple-silicon", intel: "intel"

  version "1.2.2"
  sha256 arm:   "f1bd9def233da0b84aef95b5eb17f98d06a651362cefa6c2a43b9c536dcbcb54",
         intel: "b80b97b836397216fe477d3ccccc14dbc7a5488bbca17b155150b29f748595fe"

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
