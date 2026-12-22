# Copia della cask del tap ic8tem/homebrew-tap (Casks/ya-prop.rb), aggiornata da sola ogni giorno nel tap.
cask "ya-prop" do
  arch arm: "apple-silicon", intel: "intel"

  version "1.0.0"
  sha256 arm:   "d0556b05fc2c486ec3c7310d1ad6236a13fd6a9ddd35f148667c0238df3087b6",
         intel: "4d85d12ad99f07cc2881519e783f99e4ec24961715c032290b71541fd84f5680"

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
