import ServiceManagement

enum SMAppServiceSettings {
    static func open() { SMAppService.openSystemSettingsLoginItems() }
}
