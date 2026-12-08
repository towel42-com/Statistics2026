declare const ApiClient: any;
declare const Dashboard: any;
declare const Tabulator: any;
declare const define: any;
declare const require: any;
interface Window {
    MyPluginHelpers: Record<string, any>; // or a specific interface/type if you want stronger typing
    Helpers: Record<string, any>;
}