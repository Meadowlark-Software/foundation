// A file imported with ?raw is its text, as Vite reads it.
declare module '*?raw' {
    const text: string;
    export default text;
}
