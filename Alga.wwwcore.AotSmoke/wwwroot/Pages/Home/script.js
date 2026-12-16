export function HomeUIS() {
    const model = JSON.parse(document.getElementById('page-model').textContent);
    const main = document.createElement('main');
    const heading = document.createElement('h1');
    heading.textContent = model.Name;
    const status = document.createElement('p');
    status.textContent = 'Dynamic code: ' + model.DynamicCodeSupported + '; JSON reflection: ' + model.ReflectionEnabled;
    main.append(heading, status);
    document.body.append(main);
}
