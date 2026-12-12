import SwiftUI
import WallCore

struct ExtensionsView: View {
    @EnvironmentObject var model: AppModel
    @Binding var tab: Tab
    @StateObject private var loading = Box(false)
    @StateObject private var choice = Box<String?>(nil)
    @StateObject private var failed = Box(false)

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 18) {
                Text(L.t("extensions")).font(Theme.serif(26, weight: .bold))
                DoubleRule()
                HStack(alignment: .top, spacing: 30) {
                    VStack(alignment: .leading, spacing: 16) {
                        Text(L.t("albumEdition")).font(Theme.serif(16, italic: true))
                        Text(L.t("swiftGallery")).font(Theme.masthead(52))
                        Text(L.t("packIntro")).font(Theme.serif(17)).lineSpacing(6)
                    }
                    Spacer()
                    VStack(alignment: .leading, spacing: 15) {
                        if let first = SwiftAlbum.all.first {
                            let preferred = choice.value ?? model.album?.id ?? "1989tv"
                            let selected = SwiftAlbum.all.first { $0.id == preferred } ?? first
                            Picker(L.t("album"), selection: Binding(get: { selected.id }, set: { choice.value = $0 })) {
                                ForEach(SwiftAlbum.all) { entry in
                                    Text(entry.title).tag(entry.id)
                                }
                            }
                            Button(L.t("packBrowse")) {
                                model.selectAlbum(selected)
                                tab = .browse
                            }.buttonStyle(InkButtonStyle())
                        } else {
                            Button(L.t("packInstall")) {
                                loading.value = true
                                failed.value = false
                                Task {
                                    do { try await AlbumPack.download() }
                                    catch { failed.value = true }
                                    loading.value = false
                                }
                            }.buttonStyle(InkButtonStyle()).disabled(loading.value)
                            if loading.value { ProgressView() }
                            if failed.value { Text(L.t("packError")) }
                        }
                        Text(L.t("packNotice")).font(Theme.serif(14)).foregroundStyle(Theme.muted).lineSpacing(4)
                        Link(L.t("packSources"), destination: URL(string: "https://a1024053774.github.io/EnWallPaper/extensions.html")!)
                    }.frame(width: 340)
                }.padding(.vertical, 14)
                InkRule(weight: 0.7)
            }.padding(.vertical, 16)
        }
    }
}
