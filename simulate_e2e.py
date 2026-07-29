import requests
from bs4 import BeautifulSoup
import urllib.parse
import sys

BASE_URL = 'http://localhost:5041'
ADMIN_EMAIL = 'admin@techstore.com'
ADMIN_PASS = 'Admin@1234'
CLIENT_EMAIL = 'cliente@techstore.com'
CLIENT_PASS = 'Cliente@1234'

def get_csrf_token(soup):
    token = soup.find('input', {'name': '__RequestVerificationToken'})
    return token['value'] if token else None

def login(session, email, password):
    r = session.get(f'{BASE_URL}/Account/Login')
    soup = BeautifulSoup(r.text, 'html.parser')
    token = get_csrf_token(soup)
    data = {
        'Email': email,
        'Password': password,
        '__RequestVerificationToken': token,
        'RememberMe': 'false'
    }
    r2 = session.post(f'{BASE_URL}/Account/Login', data=data, allow_redirects=False)
    if r2.status_code == 302:
        print(f"[OK] Logged in as {email}")
        return True
    else:
        print(f"[FAIL] Login failed for {email}. Status: {r2.status_code}")
        return False

def create_category(session):
    r = session.get(f'{BASE_URL}/Categorias/Create')
    soup = BeautifulSoup(r.text, 'html.parser')
    token = get_csrf_token(soup)
    data = {
        'Nombre': 'Laptops',
        'Descripcion': 'Equipos portatiles',
        'Activo': 'true',
        '__RequestVerificationToken': token
    }
    r2 = session.post(f'{BASE_URL}/Categorias/Create', data=data, allow_redirects=False)
    if r2.status_code == 302:
        print(f"[OK] Category created")
    else:
        print(f"[FAIL] Category creation failed. Status: {r2.status_code}")

def create_provider(session):
    r = session.get(f'{BASE_URL}/Proveedores/Create')
    soup = BeautifulSoup(r.text, 'html.parser')
    token = get_csrf_token(soup)
    data = {
        'Nombre': 'Dell Ecuador',
        'Telefono': '0999999999',
        'Email': 'contact@dell.ec',
        'Activo': 'true',
        '__RequestVerificationToken': token
    }
    r2 = session.post(f'{BASE_URL}/Proveedores/Create', data=data, allow_redirects=False)
    if r2.status_code == 302:
        print(f"[OK] Provider created")
    else:
        print(f"[FAIL] Provider creation failed. Status: {r2.status_code}")

def create_product(session, name, price, stock):
    r = session.get(f'{BASE_URL}/Productos/Create')
    soup = BeautifulSoup(r.text, 'html.parser')
    token = get_csrf_token(soup)
    
    # Get the latest category and provider created
    cat_id = soup.find('select', {'id': 'CategoriaId'}).find_all('option')[-1]['value']
    prov_id = soup.find('select', {'id': 'ProveedorId'}).find_all('option')[-1]['value']
    gar_id = soup.find('select', {'id': 'GarantiaId'}).find_all('option')[-1]['value']

    data = {
        'Nombre': name,
        'Precio': str(price).replace('.', ','), # ASP.NET Core often expects locale-specific format if not invariant, let's use invariant if possible, or just integers
        'Stock': str(stock),
        'Activo': 'true',
        'CategoriaId': cat_id,
        'ProveedorId': prov_id,
        'GarantiaId': gar_id,
        '__RequestVerificationToken': token
    }
    r2 = session.post(f'{BASE_URL}/Productos/Create', data=data, allow_redirects=False)
    if r2.status_code == 302:
        print(f"[OK] Product created: {name}")
    else:
        print(f"[FAIL] Product creation failed: {name}. Status: {r2.status_code}")

def add_to_cart(session, product_name):
    r = session.get(f'{BASE_URL}/Tienda')
    soup = BeautifulSoup(r.text, 'html.parser')
    
    product_form = None
    for panel in soup.find_all('div', class_='panel'):
        title = panel.find('h3')
        if title and product_name in title.text:
            form = panel.find('form', action=lambda x: x and '/Carrito/Agregar' in x)
            if form:
                product_form = form
                break
    
    if product_form:
        action = product_form['action']
        token = product_form.find('input', {'name': '__RequestVerificationToken'})['value']
        prod_id = product_form.find('input', {'name': 'productoId'})['value']
        data = {
            'productoId': prod_id,
            'cantidad': '1',
            '__RequestVerificationToken': token
        }
        r2 = session.post(f'{BASE_URL}{action}', data=data, allow_redirects=False)
        print(f"[OK] Added {product_name} to cart (Status: {r2.status_code})")
        return True
    else:
        print(f"[FAIL] Product not found in store: {product_name}")
        return False

def checkout(session):
    r = session.get(f'{BASE_URL}/Carrito')
    soup = BeautifulSoup(r.text, 'html.parser')
    token = get_csrf_token(soup)
    # Check what form submits to Checkout
    r2 = session.get(f'{BASE_URL}/Carrito/Checkout')
    soup2 = BeautifulSoup(r2.text, 'html.parser')
    
    form = soup2.find('form', action=lambda a: 'IniciarPago' in a if a else False)
    if not form:
        print("[FAIL] Checkout form not found")
        return
        
    data = {}
    for input_tag in form.find_all('input'):
        name = input_tag.get('name')
        if name:
            data[name] = input_tag.get('value', '')
            
    # Set MetodoPagoId just in case it's a select or radio
    if 'metodoPagoId' not in data:
        data['metodoPagoId'] = '1'
        
    action = form['action']
    r3 = session.post(f'{BASE_URL}{action}', data=data, allow_redirects=False)
    
    if r3.status_code == 302:
        location = r3.headers.get('Location')
        if location and 'Pagos/Simulador' in location:
            # Extract referencia
            import urllib.parse
            parsed_url = urllib.parse.urlparse(location)
            params = urllib.parse.parse_qs(parsed_url.query)
            referencia = params.get('referencia', [None])[0]
            
            if referencia:
                print(f"[INFO] Redirected to Simulador. Referencia: {referencia}")
                r4 = session.get(f'{BASE_URL}/Pagos/Retorno?id={referencia}', allow_redirects=False)
                if r4.status_code in [302, 200]:
                    print(f"[OK] Payment approved via Retorno (Status: {r4.status_code})")
                else:
                    print(f"[FAIL] Payment approval failed. Status: {r4.status_code}")
            else:
                print("[FAIL] No referencia found in redirect URL")
        else:
            print(f"[OK] Checkout completed (Redirected to: {location})")
    else:
        print(f"[FAIL] Checkout failed. Status: {r3.status_code}")

def main():
    print("=== STARTING ADMIN FLOW ===")
    s_admin = requests.Session()
    if not login(s_admin, ADMIN_EMAIL, ADMIN_PASS):
        return
    
    create_category(s_admin)
    create_provider(s_admin)
    create_product(s_admin, 'Dell XPS 15', 1500, 10)
    create_product(s_admin, 'Dell Inspiron', 800, 5)
    
    print("\n=== STARTING CLIENT FLOW ===")
    s_client = requests.Session()
    if not login(s_client, CLIENT_EMAIL, CLIENT_PASS):
        return
    
    if add_to_cart(s_client, 'Dell XPS 15'):
        checkout(s_client)

    print("\n=== DONE ===")

if __name__ == '__main__':
    main()
