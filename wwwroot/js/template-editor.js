// Template Editor JavaScript
document.addEventListener('DOMContentLoaded', function() {
    const form = document.getElementById('templateForm');
    if (form) {
        form.addEventListener('submit', function(e) {
            e.preventDefault();
            saveTemplate();
        });
    }
});

function formatText(command) {
    document.execCommand(command, false, null);
    document.getElementById('templateBody').focus();
}

function insertVariable() {
    document.getElementById('variableModal').classList.remove('hidden');
}

function closeVariableModal() {
    document.getElementById('variableModal').classList.add('hidden');
}

function insertVariableAtCursor(variableName) {
    const editor = document.getElementById('templateBody');
    const variable = `{{${variableName}}}`;
    
    // Insertar en la posición del cursor
    const selection = window.getSelection();
    if (selection.rangeCount > 0) {
        const range = selection.getRangeAt(0);
        range.deleteContents();
        const textNode = document.createTextNode(variable);
        range.insertNode(textNode);
        range.setStartAfter(textNode);
        range.setEndAfter(textNode);
        selection.removeAllRanges();
        selection.addRange(range);
    } else {
        // Si no hay selección, insertar al final
        editor.innerHTML += variable;
    }
    
    closeVariableModal();
    editor.focus();
}

function extractVariables() {
    const subject = document.getElementById('templateSubject').value;
    const body = document.getElementById('templateBody').innerHTML;
    const content = subject + ' ' + body;
    
    fetch('/templates/api/templates/extract-variables', {
        method: 'POST',
        headers: {
            'Content-Type': 'application/json',
        },
        body: JSON.stringify({ content: content })
    })
    .then(response => response.json())
    .then(data => {
        if (data.success && data.variables.length > 0) {
            alert('Variables encontradas:\n' + data.variables.join(', '));
        } else {
            alert('No se encontraron variables en el template');
        }
    })
    .catch(error => {
        console.error('Error:', error);
        alert('Error al extraer variables');
    });
}

function previewTemplate() {
    const subject = document.getElementById('templateSubject').value;
    const body = document.getElementById('templateBody').innerHTML;
    
    // Valores de prueba para las variables
    const testVariables = {
        name: 'Juan Pérez',
        email: 'juan@example.com',
        company: 'Empresa Ejemplo',
        date: new Date().toLocaleDateString('es-ES'),
        time: new Date().toLocaleTimeString('es-ES'),
        subject: 'Reunión de seguimiento',
        sender: 'maria@example.com',
        myName: 'Tu Nombre',
        myEmail: 'tu@email.com',
        myCompany: 'Tu Empresa'
    };
    
    // Reemplazar variables en el asunto
    let previewSubject = subject;
    Object.keys(testVariables).forEach(key => {
        previewSubject = previewSubject.replace(new RegExp(`\\{\\{${key}\\}\\}`, 'g'), testVariables[key]);
    });
    
    // Reemplazar variables en el cuerpo
    let previewBody = body;
    Object.keys(testVariables).forEach(key => {
        previewBody = previewBody.replace(new RegExp(`\\{\\{${key}\\}\\}`, 'g'), testVariables[key]);
    });
    
    document.getElementById('previewSubject').textContent = previewSubject;
    document.getElementById('previewBody').innerHTML = previewBody;
    document.getElementById('previewArea').classList.remove('hidden');
}

function testTemplate() {
    const subject = document.getElementById('templateSubject').value;
    const body = document.getElementById('templateBody').innerHTML;
    
    if (!subject && !body.trim()) {
        alert('Por favor, completa el asunto o el cuerpo del template');
        return;
    }
    
    previewTemplate();
    alert('Vista previa generada. Revisa la sección de vista previa.');
}

function saveTemplate() {
    const templateId = window.templateData?.id;
    const name = document.getElementById('templateName').value;
    const description = document.getElementById('templateDescription').value;
    const subject = document.getElementById('templateSubject').value;
    const body = document.getElementById('templateBody').innerHTML;
    const category = document.getElementById('templateCategory').value;
    const tagsInput = document.getElementById('templateTags').value;
    const tags = tagsInput.split(',').map(t => t.trim()).filter(t => t.length > 0);
    
    if (!name || !category) {
        alert('Por favor, completa el nombre y la categoría del template');
        return;
    }
    
    const templateData = {
        name: name,
        description: description,
        subject: subject,
        body: body,
        category: category,
        tags: tags,
        isShared: false
    };
    
    const url = templateId 
        ? `/templates/api/templates/${templateId}`
        : '/templates/api/templates';
    const method = templateId ? 'PUT' : 'POST';
    
    if (templateId) {
        templateData.id = templateId;
    }
    
    fetch(url, {
        method: method,
        headers: {
            'Content-Type': 'application/json',
        },
        body: JSON.stringify(templateData)
    })
    .then(response => response.json())
    .then(data => {
        if (data.success) {
            window.location.href = '/templates';
        } else {
            alert('Error al guardar: ' + (data.error || 'Error desconocido'));
        }
    })
    .catch(error => {
        console.error('Error:', error);
        alert('Error al guardar el template');
    });
}

