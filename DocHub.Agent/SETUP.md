# DocHub Agent Setup Guide

This guide will help you set up and run the DocHub Agent system.

## Prerequisites

- Python 3.11+
- Node.js 18+
- DocHub.ER backend running on localhost:5000

## Quick Start

### 1. Start DocHub.ER Backend

Make sure your existing DocHub.ER backend is running on `http://localhost:5000`.

### 2. Setup MCP Server

```bash
cd DocHub.Agent/mcp-server

# Create virtual environment
python -m venv venv

# Activate virtual environment
# On Windows:
venv\Scripts\activate
# On macOS/Linux:
source venv/bin/activate

# Install dependencies
pip install -r requirements.txt

# Copy and configure environment
cp .env.example .env
# Edit .env with your DocHub.ER JWT settings

# Run the server
python run_server.py --http
```

The MCP server will start on `http://localhost:3100`.

### 3. Setup React UI

```bash
cd DocHub.Agent/agent-ui

# Install dependencies
npm install

# Copy and configure environment
cp .env.example .env
# Edit .env if needed

# Start development server
npm run dev
```

The React UI will start on `http://localhost:5173`.

### 4. Access the Application

1. Open `http://localhost:5173` in your browser
2. Login with your DocHub credentials
3. Start chatting with the AI agent!

## Configuration

### MCP Server Configuration (.env)

```env
# DocHub API Configuration
DOCHUB_API_URL=http://localhost:5000/api
JWT_SECRET=your_jwt_secret_here  # Must match DocHub.ER
JWT_ISSUER=DocHub                # Must match DocHub.ER
JWT_AUDIENCE=DocHubUsers         # Must match DocHub.ER

# MCP Server Configuration
MCP_SERVER_PORT=3100
TEMP_FILE_PATH=./temp_uploads
LOG_LEVEL=INFO

# File Upload Limits
MAX_FILE_SIZE_MB=50
ALLOWED_FILE_TYPES=.xlsx,.xls,.docx,.pdf,.jpg,.jpeg,.png
```

### React UI Configuration (.env)

```env
# DocHub API Configuration
VITE_DOCHUB_API_URL=http://localhost:5000/api
VITE_SIGNALR_URL=http://localhost:5000/notificationHub

# MCP Server Configuration
VITE_MCP_SERVER_URL=http://localhost:3100
```

## Example Usage

### Send Experience Letters

1. Upload an Excel file with employee data
2. Say: "Send experience letters to these employees"
3. The agent will process the Excel file and send emails

### Generate Documents

1. Upload a Word template and Excel data
2. Say: "Generate offer letters for all employees"
3. The agent will create personalized documents

### Check Status

- "Show me the email status for job ID 123"
- "List all my templates"
- "Get dashboard analytics"

## Troubleshooting

### MCP Server Issues

- Check that DocHub.ER is running on port 5000
- Verify JWT settings match your DocHub.ER configuration
- Check logs for authentication errors

### React UI Issues

- Ensure MCP server is running on port 3100
- Check browser console for connection errors
- Verify environment variables are set correctly

### File Upload Issues

- Check file size limits (50MB max)
- Verify file types are allowed
- Ensure temp directory has write permissions

## Development

### Adding New Tools

1. Create a new tool class in `mcp-server/src/tools/`
2. Implement the tool methods
3. Register the tool in `server.py`
4. Update the HTTP server in `server_http.py`

### Customizing the UI

1. Modify components in `agent-ui/src/components/`
2. Update styles in `agent-ui/src/index.css`
3. Add new services in `agent-ui/src/services/`

## Production Deployment

### Docker (Recommended)

Create Dockerfiles for both MCP server and React UI, then use docker-compose for orchestration.

### Manual Deployment

1. Build React UI: `npm run build`
2. Serve static files with nginx
3. Run MCP server with gunicorn or similar
4. Configure reverse proxy for API routing

## Security Considerations

- Use HTTPS in production
- Set strong JWT secrets
- Implement rate limiting
- Validate all file uploads
- Use environment variables for secrets

